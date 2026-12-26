"""Собирает шейдеры обоев: src/Wallpaper/Shaders/*.hlsl -> .cso рядом. Запускать после правки любого .hlsl, готовое лежит в git.
Видеокарта и SDK не нужны, компилятор есть в самой Windows."""
import ctypes as c, pathlib, sys, time
from concurrent.futures import ThreadPoolExecutor
here = pathlib.Path(__file__).resolve().parent.parent / 'src' / 'Wallpaper' / 'Shaders'
dll = c.WinDLL('d3dcompiler_47.dll')

def text(blob):
    table = c.cast(c.cast(blob, c.POINTER(c.c_void_p))[0], c.POINTER(c.c_void_p))
    data = c.WINFUNCTYPE(c.c_void_p, c.c_void_p)(table[3])(blob)
    return c.string_at(data, c.WINFUNCTYPE(c.c_size_t, c.c_void_p)(table[4])(blob))

def build(path):
    code, out, err, t = path.read_bytes(), c.c_void_p(), c.c_void_p(), time.time()
    hr = dll.D3DCompile(code, c.c_size_t(len(code)), str(path).encode('mbcs'), None, c.c_void_p(1), b'main',
        b'vs_5_0' if path.stem == 'full' else b'ps_5_0', 1 << 15, 0, c.byref(out), c.byref(err))
    said = text(err).decode('mbcs', 'replace') if err else ''
    if hr >= 0: path.with_suffix('.cso').write_bytes(text(out))
    errors = [l for l in said.splitlines() if 'error' in l][:6]
    return hr >= 0, f'{path.stem}: ' + ('\n  '.join(errors) if errors else f'{path.with_suffix(".cso").stat().st_size} байт, {time.time() - t:.1f} с')

with ThreadPoolExecutor(3) as pool:
    done = list(pool.map(build, [p for p in sorted(here.glob('*.hlsl')) if p.stem not in ('common', 'glass')]))
print('\n'.join(m for _, m in done))
sys.exit(0 if all(ok for ok, _ in done) else 1)
