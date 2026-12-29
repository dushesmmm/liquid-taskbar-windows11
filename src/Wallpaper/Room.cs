using System.Numerics;
using System.Runtime.InteropServices.WindowsRuntime;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Комнаты «Винил» и «BeoSound»: запечённый свет, шесть последних обложек и механика. Диск - это альбом: сменилась обложка - сменился диск.
/// Повадки настоящего BeoSound 9000: диск докручивается до исходного положения, гаснет дуга, каретка едет с разгоном и торможением, дуга зажигается, диск раскручивается.</summary>
sealed partial class Room(WallGpu gpu, int coverPixels) : IDisposable
{
    public const int Slots = 6;
    const int Spare = 6, Layers = 8; // Spare - что лежало в гнезде до подмены
    const float RestArm = 2.42f, Outer = 1.82f, Inner = 0.80f; // где игла: в стороне, на первой дорожке, у этикетки

    readonly List<IDisposable> held = [];
    bool walls, far;
    ID3D11Texture2D? art;
    WallScene? now;
    int filled, current = -1, before = -1, stack = -1, tall;
    float angle, speed, arm = RestArm, lift = 1, mix = 1, sled, sledSpeed, lit, level = 0.55f;

    public static bool Is(WallScene s) => s is WallScene.Vinyl or WallScene.Beosound;
    /// <summary>Что-то ещё едет или крутится.</summary>
    public bool Moving { get; private set; }

    /// <param name="height">Высота самого большого монитора: мельче - экономим память, крупнее незачем.</param>
    /// <param name="wide">Нужна и пустая стена для соседних мониторов.</param>
    /// <param name="beyond">Нужна стена дальше основной картины, см. RoomView.</param>
    public void Use(WallScene scene, int height, bool wide, bool beyond)
    {
        if (!Is(scene)) { if (now != null) Drop(); return; }
        if (now == scene && tall == height && walls == wide && far == beyond) return;
        if (now != scene) Unload();
        Drop();
        (now, tall, walls, far) = (scene, height, wide, beyond);
        var name = scene == WallScene.Vinyl ? "deck" : "beo";
        (string File, int Slot)[] parts = [("key.jpg", 1), ("glow.jpg", 2), ("day.jpg", 3), ("mask.png", 4),
            .. scene == WallScene.Vinyl ? new[] { ("arm.jpg", 8), ("armday.jpg", 9), ("armmask.png", 10), ("shade.jpg", 11), ("shadeday.jpg", 12), ("bare.jpg", 13), ("bareday.jpg", 14), ("bareglow.jpg", 17) } : [],
            .. wide ? new[] { ("wall.jpg", 15), ("wallday.jpg", 16) } : [],
            .. beyond ? new[] { ("farkey.jpg", 18), ("farglow.jpg", 19), ("farday.jpg", 20) } : [],
            .. wide && beyond ? new[] { ("farwall.jpg", 21), ("farwallday.jpg", 22) } : []];
        var pictures = Task.WhenAll(parts.Select(p => Task.Run(() => Decode($"{name}-{p.File}", Math.Min(height, 1620))))).GetAwaiter().GetResult();
        for (var i = 0; i < pictures.Length; i++)
        {
            var (pixels, w, h) = pictures[i];
            var texture = gpu.Device.CreateTexture2D<byte>(pixels, Format.B8G8R8A8_UNorm, (uint)w, (uint)h, mipLevels: 1);
            Bind(parts[i].Slot, texture);
        }
        art = gpu.Device.CreateTexture2D(new Texture2DDescription
        {
            Width = (uint)coverPixels, Height = (uint)coverPixels, MipLevels = 0, ArraySize = Layers, Format = Format.B8G8R8A8_UNorm, SampleDescription = new(1, 0),
            Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource, MiscFlags = ResourceOptionFlags.GenerateMips,
        });
        Bind(5, art);
        for (var i = 0; i < Slots; i++) if (discs[i] is { } d) Upload(d, i);
        sled = Math.Max(0, current);
    }

    void Bind(int slot, ID3D11Texture2D texture)
    {
        var view = gpu.Device.CreateShaderResourceView(texture);
        gpu.Context.PSSetShaderResource((uint)slot, view);
        held.Add(view);
        held.Add(texture);
        if (slot == 5) artView = view;
    }
    ID3D11ShaderResourceView? artView;

    static async Task<(byte[], int, int)> Decode(string name, int height)
    {
        using var s = typeof(Room).Assembly.GetManifestResourceStream("room." + name) ?? throw new FileNotFoundException(name);
        using var memory = new InMemoryRandomAccessStream();
        var into = memory.AsStreamForWrite();
        await s.CopyToAsync(into);
        await into.FlushAsync(); // иначе хвост до 16 КБ останется в буфере
        memory.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(memory);
        var (h, w) = (Math.Min(height, (int)decoder.PixelHeight), 0);
        w = (int)MathF.Round((float)decoder.PixelWidth * h / decoder.PixelHeight);
        var size = new BitmapTransform { ScaledWidth = (uint)w, ScaledHeight = (uint)h, InterpolationMode = BitmapInterpolationMode.Fant };
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, size, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        return (data.DetachPixelData(), w, h);
    }

    void Upload(byte[] cover, int layer)
    {
        if (art == null) return;
        gpu.Context.UpdateSubresource(cover, art, art.CalculateSubResourceIndex(0, (uint)layer, out _), (uint)(coverPixels * 4));
        gpu.Context.GenerateMips(artView!);
    }

    /// <param name="still">Движение выключено: кадр рисуют редко, поэтому всё сразу стоит на своих местах.</param>
    public void Step(float dt, bool playing, float at, float length, bool still)
    {
        if (now == null) { Moving = false; return; }
        if (still) { Jump(at, length); return; }
        Fade(dt);
        // Переключили свет в настройках: рассвет за пару секунд, а не щелчком.
        day = day < 0 ? Light : day + Math.Clamp(Light - day, -dt / 1.5f, dt / 1.5f);
        // Уже переключили дальше - эту смену доигрываем быстро.
        mix = MathF.Min(1, mix + dt / (now == WallScene.Beosound ? 1.6f : waiting != null ? 2.2f : 6.4f));
        if (waiting is { } w && mix >= 1) { waiting = null; Play(w); }
        level += ((playing ? 1 : 0.5f) - level) * (1 - MathF.Exp(-dt * 1.8f));
        if (now == WallScene.Vinyl) Vinyl(dt, playing, at, length); else Changer(dt, playing);
        Moving = playing || MathF.Abs(day - Light) > 0.003f || fades.Count > 0 || mix < 1 || MathF.Abs(speed) > 0.01f || MathF.Abs(level - 0.5f) > 0.01f || lit > 0.01f || MathF.Abs(sled - Math.Max(0, current)) > 0.001f || lift < 0.99f;
        if (angle > MathF.Tau * 64) angle -= MathF.Tau * 64;
    }

    void Jump(float at, float length)
    {
        Fade(60);
        if (waiting is { } w) { waiting = null; Play(w); }
        (day, mix, speed, sledSpeed, angle, level) = (Light, 1, 0, 0, 0, 0.5f);
        sled = Math.Max(0, current);
        if (late != null) Settle();
        lit = current < 0 ? 0 : 1;
        arm = current < 0 ? RestArm : Groove(at, length);
        lift = current < 0 ? 1 : 0;
        Moving = false;
    }

    static float Groove(float at, float length) => length > 0 ? Outer + (Inner - Outer) * Math.Clamp(at / length, 0, 1) : (Outer + Inner) / 2;

    void Vinyl(float dt, bool playing, float at, float length)
    {
        var swap = mix < 0.88f; // меняют пластинку: диск стоит, тонарм в стороне
        if (swap) playing = false;
        speed += ((playing ? 3.49f : 0) - speed) * (1 - MathF.Exp(-dt * (playing ? 2.4f : swap ? 6 : 1.3f))); // 33 и треть оборота
        angle += speed * dt;
        var groove = Groove(at, length);
        // Далеко ехать - игла сначала поднимается, потом тонарм едет, потом опускается.
        var far = MathF.Abs(groove - arm) > 0.02f;
        if (swap) groove = RestArm;
        var up = !playing || far;
        lift += ((up ? 1 : 0) - lift) * (1 - MathF.Exp(-dt * 5));
        if (current < 0) groove = RestArm;
        if (!playing && current >= 0 && !swap) return;
        if (MathF.Abs(groove - arm) > 0.02f && lift < 0.7f) return;
        var step = MathF.Max(0.0004f, MathF.Min(swap ? 3.4f : 1.4f, 0.12f + MathF.Abs(groove - arm) * (swap ? 7 : 2.4f))) * dt;
        arm += Math.Clamp(groove - arm, -step, step);
    }

    void Changer(float dt, bool playing)
    {
        var to = Math.Max(0, current);
        if (late is { } l && MathF.Abs(sled - l.Slot) < 0.05f) Settle();
        var there = MathF.Abs(sled - to) < 0.004f && MathF.Abs(sledSpeed) < 0.02f;
        if (playing && there && mix >= 0.45f)
        {
            lit += (1 - lit) * (1 - MathF.Exp(-dt * 4));
            speed += (9.5f - speed) * (1 - MathF.Exp(-dt * 1.1f)); // настоящий крутит от 200 до 500 оборотов: рисунок слился бы в круг
            angle += speed * dt;
            return;
        }
        lit += (0 - lit) * (1 - MathF.Exp(-dt * 6));
        // Диск тормозит и встаёт ровно так, как лежал.
        var rest = MathF.Ceiling(angle / MathF.Tau - 0.0005f) * MathF.Tau - angle;
        if (angle != 0)
        {
            speed = MathF.Min(speed, MathF.Max(0.35f, MathF.Sqrt(2 * 7f * rest)));
            if (speed < 0.35f) speed = 0.35f;
            angle += speed * dt;
            if (rest <= speed * dt * 1.01f || rest < 0.004f) (angle, speed) = (0, 0);
            if (angle != 0) return;
        }
        if (there) { (sled, sledSpeed) = (to, 0); return; }
        // Разгон и торможение с одним ускорением: до соседнего диска около секунды, через весь корпус - две с половиной.
        const float push = 3.6f;
        var way = to - sled;
        var fast = MathF.Sqrt(2 * push * MathF.Abs(way)) * MathF.Sign(way);
        sledSpeed += Math.Clamp(fast - sledSpeed, -push * 1.6f * dt, push * dt * 1.0f + (fast < sledSpeed ? push * dt : 0));
        if (MathF.Sign(way) > 0) sledSpeed = MathF.Min(sledSpeed, fast); else sledSpeed = MathF.Max(sledSpeed, fast);
        sled += sledSpeed * dt;
        if (MathF.Abs(to - sled) < 0.004f) (sled, sledSpeed) = (to, 0);
    }

    /// <summary>Диск, которым отмечена каретка: пока она едет, крутить и светить нечего.</summary>
    public FrameData Fill(in FrameData f, bool song, float at)
    {
        var beo = now == WallScene.Beosound;
        return f with
        {
            Deck = new(angle % MathF.Tau, beo ? lit : arm, lift, day < 0 ? Light : day),
            Show = new(sled, mix, song ? at : -1, level),
            Discs = new(Math.Max(0, current), Math.Max(0, beo ? (int)MathF.Round(sled) : before), Math.Max(0, stack), filled),
            Pile = new(Played(1), Played(2), Played(3), Played(4)),
        };
    }

    int Played(int back) => pile.Count >= back ? pile[^back] : -1;

    float day = -1; // -1 - кадров ещё не было
    static float Light => Settings.Current.WallLight switch { WallLight.Day => 1, WallLight.Night => 0, _ => Daylight(DateTime.Now) };

    /// <summary>Сколько дня за окном: светает с семи до девяти, темнеет с пяти до семи.</summary>
    static float Daylight(DateTime t)
    {
        if (Environment.GetEnvironmentVariable("WINDOWSBAR_HOUR") is { } set && Demo.On) t = DateTime.Today.AddHours(double.Parse(set, System.Globalization.CultureInfo.InvariantCulture));
        var h = (float)t.TimeOfDay.TotalHours;
        static float Ease(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
        return Ease((h - 7) / 2) * (1 - Ease((h - 17) / 2));
    }

    void Drop()
    {
        for (uint i = 1; i <= 22; i++) gpu.Context.PSSetShaderResource(i, null!);
        held.ForEach(h => h.Dispose());
        held.Clear();
        (art, artView, now) = (null, null, null);
    }

    public void Dispose() => Drop();
}
