// Печёт комнаты для обоев «Винил» и «BeoSound». Запуск: dotnet run --project tools/room -c Release -- deck|beo [ширина] [лучей] [куда] [слои].
// Готовое лежит в src/Wallpaper/Rooms, запускать только после правки deck.hlsl, beo.hlsl, trace.hlsli и мест предметов в Shaders.
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

var room = args[0];
int wide = args.Length > 1 ? int.Parse(args[1]) : 3840, rays = args.Length > 2 ? int.Parse(args[2]) : 1000;
var folder = Path.GetFullPath(args.Length > 3 ? args[3] : "src/Wallpaper/Rooms");
var layers = args.Length > 4 ? args[4] : "0123";
// Слой с точкой (например .0) - далёкая стена: 3,6 на 2,2 вместо 2,37 на 1, для узких и очень широких мониторов. Пекли так: 2304 300 src/Wallpaper/Rooms .012bc
var far = layers.StartsWith('.');
layers = layers.TrimStart('.');
var tall = far ? wide * 22 / 36 : wide * 27 / 64;
Directory.CreateDirectory(folder);

D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.None, [FeatureLevel.Level_11_0], out ID3D11Device? made).CheckError();
using var device = made!;
var gpu = device.ImmediateContext;
using var shader = device.CreateComputeShader(Compiler.Build($"tools/room/{room}.hlsl"));
using var sum = device.CreateTexture2D(new Texture2DDescription { Width = (uint)wide, Height = (uint)tall, MipLevels = 1, ArraySize = 1, Format = Format.R32G32B32A32_Float, SampleDescription = new(1, 0), BindFlags = BindFlags.UnorderedAccess });
using var view = device.CreateUnorderedAccessView(sum);
using var copy = device.CreateTexture2D(new Texture2DDescription { Width = (uint)wide, Height = (uint)tall, MipLevels = 1, ArraySize = 1, Format = Format.R32G32B32A32_Float, SampleDescription = new(1, 0), Usage = ResourceUsage.Staging, CPUAccessFlags = CpuAccessFlags.Read });
using var job = device.CreateBuffer(new BufferDescription(32, BindFlags.ConstantBuffer));
using var done = device.CreateQuery(new QueryDescription(QueryType.Event));
gpu.CSSetShader(shader);
gpu.CSSetConstantBuffer(0, job);
gpu.CSSetUnorderedAccessView(0, view);

// b и c - пустая стена у обеих комнат. С 4 по a и d - только у вертушки: тонармы ночью и днём, их силуэт, две тени, она же ночью и днём без пластинки, обложки и стопки.
string[] names = ["key", "glow", "day", "mask", "arm", "armday", "armmask", "shade", "shadeday", "bare", "bareday", "wall", "wallday", "bareglow"];
int[] lights = [0, 1, 2, 3, 0, 2, 3, 0, 2, 0, 2, 0, 2, 1];
uint[] modes = [0, 0, 0, 0, 1, 1, 1, 2, 2, 3, 3, 4, 4, 3];
foreach (var layer in layers.Select(c => c >= 'a' ? c - 'a' + 10 : c - '0'))
{
    var clock = System.Diagnostics.Stopwatch.StartNew();
    gpu.ClearUnorderedAccessView(view, new Vortice.Mathematics.Color4(0, 0, 0, 0));
    const int tile = 256, spp = 4; // мелкими кусками: долгий вызов Windows считает зависанием видеокарты
    var need = lights[layer] == 3 ? 64 : rays;
    for (var pass = 0; pass * spp < need; pass++)
        for (var y = 0; y < tall; y += tile)
            for (var x = 0; x < wide; x += tile)
            {
                gpu.UpdateSubresource(new Job { W = (uint)wide, H = (uint)tall, X = (uint)x, Y = (uint)y, Pass = (uint)pass, Light = (uint)lights[layer], Spp = spp, Mode = modes[layer] }, job);
                gpu.Dispatch(tile / 8, tile / 8, 1);
                gpu.End(done);
                while (gpu.GetData(done, IntPtr.Zero, 0, AsyncGetDataFlags.None).Code != 0) Thread.Yield();
            }
    device.DeviceRemovedReason.CheckError();
    gpu.CopyResource(copy, sum);
    var pixels = new byte[wide * tall * 4];
    var map = gpu.Map(copy, 0, MapMode.Read);
    unsafe
    {
        for (var y = 0; y < tall; y++)
        {
            var row = (float*)((byte*)map.DataPointer + y * map.RowPitch);
            for (var x = 0; x < wide; x++)
                for (var c = 0; c < 3; c++)
                {
                    var v = row[x * 4 + c] / Math.Max(1, row[x * 4 + 3]);
                    // Свет без верхней границы укладываем в 0-1, корень бережёт тени. Обратно - unpack в rooms.hlsli.
                    if (modes[layer] == 2) v = row[x * 4] <= row[x * 4 + 1] + 1e-6f ? 1 : row[x * 4 + 1] / row[x * 4]; // доля света, что дошла
                    var e = lights[layer] == 3 || modes[layer] == 2 ? v : MathF.Sqrt(v / (1 + v));
                    pixels[(y * wide + x) * 4 + 2 - c] = (byte)Math.Clamp(e * 255 + Random.Shared.NextSingle(), 0, 255);
                }
        }
    }
    for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
    gpu.Unmap(copy, 0);
    using var memory = new InMemoryRandomAccessStream();
    var options = new BitmapPropertySet { ["ImageQuality"] = new BitmapTypedValue(0.95f, Windows.Foundation.PropertyType.Single) };
    var encoder = lights[layer] == 3 ? await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, memory) : await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, memory, options);
    encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, (uint)wide, (uint)tall, 96, 96, pixels);
    await encoder.FlushAsync();
    var file = new byte[memory.Size];
    memory.Seek(0);
    await memory.ReadAsync(file.AsBuffer(), (uint)file.Length, InputStreamOptions.None);
    var path = Path.Combine(folder, room + "-" + (far ? "far" : "") + names[layer] + (lights[layer] == 3 ? ".png" : ".jpg"));
    File.WriteAllBytes(path, file);
    Console.WriteLine($"{room}-{names[layer]}: {file.Length / 1024} KB, {clock.Elapsed.TotalSeconds:0} s");
}

[StructLayout(LayoutKind.Sequential, Size = 32)] struct Job { public uint W, H, X, Y, Pass, Light, Spp, Mode; }

static class Compiler
{
    [DllImport("d3dcompiler_47.dll")] static extern int D3DCompile(byte[] code, nint size, [MarshalAs(UnmanagedType.LPStr)] string name, nint defines, nint include, [MarshalAs(UnmanagedType.LPStr)] string entry, [MarshalAs(UnmanagedType.LPStr)] string target, uint flags, uint effect, out nint blob, out nint errors);
    static unsafe byte[] Bytes(nint blob)
    {
        var table = *(nint**)blob;
        var data = ((delegate* unmanaged[Stdcall]<nint, byte*>)table[3])(blob);
        return new ReadOnlySpan<byte>(data, (int)((delegate* unmanaged[Stdcall]<nint, nint>)table[4])(blob)).ToArray();
    }
    public static byte[] Build(string path)
    {
        var code = File.ReadAllBytes(path);
        var hr = D3DCompile(code, code.Length, Path.GetFullPath(path), 0, 1, "main", "cs_5_0", 1 << 15, 0, out var blob, out var errors);
        if (hr < 0) throw new InvalidOperationException(errors == 0 ? hr.ToString("x") : System.Text.Encoding.Default.GetString(Bytes(errors)));
        return Bytes(blob);
    }
}
