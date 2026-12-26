# Стеклянная иконка: та же кнопка «Пуск», что на баре. Пишет docs/images/icon.png.
# Размеры и формулы кромки и тени те же, что в Metrics, StartItem и Baked.
# Стекло дымчатое, а не прозрачное: на белой странице GitHub белые клетки иначе не видно.
import sys
from pathlib import Path

import numpy as np
from PIL import Image

SIDE, RADIUS, CELL, GAP, CELL_RADIUS = 44, 18, 9, 2, 2.5
ROOM = 5  # поле вокруг под тень
LIGHT = np.array([-0.55, -0.83]) / np.hypot(0.55, 0.83)  # свет сверху слева


def distance(x, y, side, r):
    qx, qy = np.abs(x) - side / 2 + r, np.abs(y) - side / 2 + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) - r + np.minimum(np.maximum(qx, qy), 0)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def over(base, color, alpha):
    """Положить цвет поверх. Цвет в base умножен на альфу."""
    a = alpha[..., None]
    return base * (1 - a) + np.concatenate([np.broadcast_to(color, (*alpha.shape, 3)) * a, a], -1)


def draw(size):
    scale = size / (SIDE + 2 * ROOM)
    axis = (np.arange(size) + 0.5) / scale - SIDE / 2 - ROOM
    x, y = np.meshgrid(axis, axis)
    d = distance(x, y, SIDE, RADIUS)
    inside = np.clip(0.5 - d * scale, 0, 1)
    image = np.zeros((size, size, 4))

    soft = 1 - smooth(-4, ROOM, distance(x, y - 1.5, SIDE, RADIUS))
    image = over(image, (0, 0, 0), 0.4 * soft * soft * (1 - inside))

    # Дымчатое тело: сверху светлее, к гнутому краю чуть плотнее.
    down = np.clip(y / SIDE + 0.5, 0, 1)[..., None]
    body = np.array([92, 96, 116]) / 255 * (1 - down) + np.array([34, 36, 48]) / 255 * down
    image = over(image, body, (0.74 + 0.14 * np.exp(d / 5)).clip(0, 0.9) * inside)

    e = 0.5
    nx = distance(x + e, y, SIDE, RADIUS) - distance(x - e, y, SIDE, RADIUS)
    ny = distance(x, y + e, SIDE, RADIUS) - distance(x, y - e, SIDE, RADIUS)
    length = np.maximum(np.hypot(nx, ny), 1e-6)
    facing = (nx * LIGHT[0] + ny * LIGHT[1]) / length
    power = 0.22 + 0.73 * np.maximum(0, facing) ** 1.6 + 0.38 * np.maximum(0, -facing) ** 2
    line = np.clip(1.3 - np.abs(d + 0.8) * 1.15, 0, 1)
    glow = np.where(d < 0, 0.3 * np.exp(np.minimum(d, 0) / 3.2), 0)
    image = over(image, (1, 1, 1), power * np.maximum(line, glow) * inside)

    middle = (CELL + GAP) / 2
    for cx in (-middle, middle):
        for cy in (-middle, middle):
            cell = distance(x - cx, y - cy, CELL, CELL_RADIUS)
            image = over(image, (1, 1, 1), np.clip(0.5 - cell * scale, 0, 1))

    alpha = image[..., 3:]
    color = np.divide(image[..., :3], alpha, out=np.zeros_like(image[..., :3]), where=alpha > 0)
    return Image.fromarray((np.concatenate([color, alpha], -1) * 255 + 0.5).clip(0, 255).astype(np.uint8), "RGBA")


if __name__ == "__main__":
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent.parent / "docs/images/icon.png"
    draw(256).save(out)
    print(out)
