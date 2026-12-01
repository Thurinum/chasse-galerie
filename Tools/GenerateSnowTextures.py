"""Generates seamless snow textures for the procedural terrain.

Every map is built from FFT band-passed noise, so it tiles perfectly. Output
overwrites the existing PNGs, keeping their GUIDs and import settings.

Usage: python Tools/GenerateSnowTextures.py [--size 512] [--out <dir>]
"""

from __future__ import annotations

import argparse
import re
from pathlib import Path

import numpy as np
from PIL import Image

DEFAULT_OUT = Path("Assets/ChasseGalerie/ProceduralTerrain/Palette/Textures")


def band(size: int, seed: int, center: float, width: float = 0.8,
         stretch: tuple[float, float] = (1.0, 1.0), angle: float = 0.0) -> np.ndarray:
    """Unit-variance noise limited to a ring of spatial frequencies (cycles per texture)."""
    rng = np.random.default_rng(seed)
    spectrum = np.fft.fft2(rng.standard_normal((size, size)))

    fy = np.fft.fftfreq(size)[:, None] * size
    fx = np.fft.fftfreq(size)[None, :] * size

    ca, sa = np.cos(angle), np.sin(angle)
    rx = fx * ca + fy * sa
    ry = -fx * sa + fy * ca

    frequency = np.sqrt((rx / stretch[0]) ** 2 + (ry / stretch[1]) ** 2)
    log_distance = np.log2(np.maximum(frequency, 1e-6) / center)
    amplitude = np.exp(-(log_distance ** 2) / (2.0 * width ** 2))

    out = np.real(np.fft.ifft2(spectrum * amplitude))
    out -= out.mean()
    deviation = out.std()
    return out / deviation if deviation > 1e-9 else out


def fbm(size: int, seed: int, base: float = 3.0, octaves: int = 6, lacunarity: float = 2.0,
        gain: float = 0.55, stretch: tuple[float, float] = (1.0, 1.0), angle: float = 0.0) -> np.ndarray:
    total = np.zeros((size, size))
    amplitude = 1.0
    weight = 0.0
    frequency = base

    for octave in range(octaves):
        total += amplitude * band(size, seed + octave * 977, frequency, 0.75, stretch, angle)
        weight += amplitude
        amplitude *= gain
        frequency *= lacunarity

    total /= max(weight, 1e-9)
    return fit(total)


def fit(values: np.ndarray, low: float = 0.0, high: float = 1.0,
        percentiles: tuple[float, float] = (1.5, 98.5)) -> np.ndarray:
    lo, hi = np.percentile(values, percentiles)
    if hi - lo < 1e-9:
        return np.full_like(values, (low + high) * 0.5)
    return low + (high - low) * np.clip((values - lo) / (hi - lo), 0.0, 1.0)


def smoothstep(edge0: float, edge1: float, values: np.ndarray) -> np.ndarray:
    t = np.clip((values - edge0) / max(edge1 - edge0, 1e-6), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def ramp(t: np.ndarray, stops: list[tuple[float, tuple[float, float, float]]]) -> np.ndarray:
    out = np.broadcast_to(np.asarray(stops[0][1], dtype=np.float64), t.shape + (3,)).copy()
    for (p0, _), (p1, color) in zip(stops, stops[1:]):
        weight = np.clip((t - p0) / max(p1 - p0, 1e-6), 0.0, 1.0)[..., None]
        out = out * (1.0 - weight) + np.asarray(color, dtype=np.float64) * weight
    return out


def snow_surface(size: int, seed: int) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Returns (height, drift, grain) for wind-carved snow."""
    drift = fbm(size, seed, base=1.6, octaves=4, gain=0.52, stretch=(3.0, 1.0), angle=-0.35)
    base = fbm(size, seed + 311, base=4.0, octaves=6, gain=0.58, stretch=(1.2, 1.0), angle=0.4)
    sastrugi = fit(1.0 - np.abs(fbm(size, seed + 622, base=5.0, octaves=6, gain=0.56,
                                     stretch=(4.5, 1.0), angle=-0.35) * 2.0 - 1.0))

    columns = np.arange(size)[None, :]
    warp = fbm(size, seed + 933, base=3.0, octaves=4) * 9.0
    ripple = 0.5 + 0.5 * np.sin(2.0 * np.pi * columns * 23.0 / size + warp)
    ripple *= smoothstep(0.15, 0.85, fbm(size, seed + 1244, base=5.0, octaves=4))

    grain = fbm(size, seed + 1555, base=42.0, octaves=4, gain=0.7)

    height = 0.44 * drift + 0.26 * base + 0.20 * sastrugi + 0.06 * ripple + 0.07 * grain
    return fit(height), drift, grain


DEEP_SNOW = [
    (0.00, (0.775, 0.805, 0.855)),
    (0.40, (0.885, 0.905, 0.940)),
    (0.72, (0.952, 0.964, 0.982)),
    (1.00, (0.998, 0.998, 1.000)),
]

PACKED_SNOW = [
    (0.00, (0.720, 0.755, 0.805)),
    (0.42, (0.848, 0.874, 0.908)),
    (0.78, (0.932, 0.946, 0.964)),
    (1.00, (0.988, 0.990, 0.996)),
]

VARIATION_SNOW = [
    (0.00, (0.800, 0.832, 0.880)),
    (0.55, (0.905, 0.925, 0.950)),
    (1.00, (0.978, 0.985, 0.995)),
]

ROCK_SNOW = [
    (0.00, (0.190, 0.208, 0.255)),
    (0.55, (0.320, 0.342, 0.390)),
    (1.00, (0.500, 0.520, 0.570)),
]


def deep_snow(size: int, seed: int) -> np.ndarray:
    height, _, grain = snow_surface(size, seed)
    shade = np.clip(-0.02 + 0.92 * height + 0.16 * (grain - 0.5), 0.0, 1.0)
    return ramp(shade, DEEP_SNOW)


def packed_snow(size: int, seed: int) -> np.ndarray:
    height, drift, grain = snow_surface(size, seed)
    streak = fbm(size, seed + 2200, base=6.0, octaves=5, gain=0.55, stretch=(7.0, 1.0), angle=-0.35)
    shade = np.clip(-0.04 + 0.88 * height + 0.18 * (streak - 0.5) + 0.14 * (grain - 0.5), 0.0, 1.0)
    shade = np.clip(shade - 0.10 * smoothstep(0.55, 1.0, drift), 0.0, 1.0)
    return ramp(shade, PACKED_SNOW)


def slope_snow_rock(size: int, seed: int) -> np.ndarray:
    rock = fbm(size, seed + 3300, base=8.0, octaves=6, gain=0.6)
    grit = fbm(size, seed + 3400, base=48.0, octaves=3, gain=0.7)
    rock_color = ramp(np.clip(0.20 + 0.68 * rock + 0.22 * (grit - 0.5), 0.0, 1.0), ROCK_SNOW)

    crack = fit(1.0 - np.abs(fbm(size, seed + 3500, base=14.0, octaves=5, gain=0.55) * 2.0 - 1.0))
    rock_color *= (0.70 + 0.30 * smoothstep(0.15, 0.55, 1.0 - crack))[..., None]

    patch = fbm(size, seed + 3600, base=1.2, octaves=4, gain=0.55, stretch=(1.7, 1.0), angle=0.25)
    ridge = fit(1.0 - np.abs(fbm(size, seed + 3650, base=1.9, octaves=4, gain=0.5,
                                 stretch=(3.2, 1.0), angle=-0.3) * 2.0 - 1.0))
    snow_mask = smoothstep(0.40, 0.62, 0.55 * patch + 0.45 * ridge)

    snow_height, _, snow_grain = snow_surface(size, seed + 3700)
    snow_shade = np.clip(0.16 + 0.74 * snow_height + 0.12 * (snow_grain - 0.5), 0.0, 1.0)
    snow_color = ramp(snow_shade, DEEP_SNOW)

    coverage = snow_mask[..., None]
    return rock_color * (1.0 - coverage) + snow_color * coverage


def drifted_variation(size: int, seed: int) -> np.ndarray:
    drifts = fbm(size, seed + 4400, base=2.2, octaves=5, gain=0.55, stretch=(2.4, 1.0), angle=-0.5)
    grain = fbm(size, seed + 4500, base=30.0, octaves=3, gain=0.7)
    shade = np.clip(0.10 + 0.82 * drifts + 0.10 * (grain - 0.5), 0.0, 1.0)
    return ramp(shade, VARIATION_SNOW)


def noise_mask(size: int, seed: int) -> np.ndarray:
    layer = fbm(size, seed + 5500, base=2.0, octaves=6, gain=0.58)
    value = np.clip(0.5 + (layer - 0.5) * 0.66, 0.14, 0.86)
    return np.repeat(value[..., None], 3, axis=-1)


def normal_height(size: int, seed: int) -> np.ndarray:
    """Smooth surface used for the normal map: broad drifts and gentle ripples, little grain."""
    drift = fbm(size, seed, base=1.6, octaves=4, gain=0.52, stretch=(3.0, 1.0), angle=-0.35)
    base = fbm(size, seed + 311, base=4.0, octaves=5, gain=0.58, stretch=(1.2, 1.0), angle=0.4)

    columns = np.arange(size)[None, :]
    warp = fbm(size, seed + 933, base=3.0, octaves=3) * 9.0
    ripple = 0.5 + 0.5 * np.sin(2.0 * np.pi * columns * 23.0 / size + warp)

    return fit(0.55 * drift + 0.30 * base + 0.15 * ripple)


def height_to_normal(height: np.ndarray, slope_scale: float) -> np.ndarray:
    du = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5
    dv = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5

    nx = -du * slope_scale
    ny = dv * slope_scale
    normal = np.stack([nx, ny, np.ones_like(height)], axis=-1)
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    return normal * 0.5 + 0.5


def save_png(path: Path, rgb: np.ndarray) -> None:
    data = np.clip(rgb * 255.0 + 0.5, 0.0, 255.0).astype(np.uint8)
    Image.fromarray(data, "RGB").save(path, optimize=True)
    print(f"  {path.name}  {data.shape[1]}x{data.shape[0]}")


def patch_meta(path: Path, max_size: int, anisotropy: int) -> None:
    """Matches the importer to the generated resolution, keeping the existing GUID."""
    meta = Path(f"{path}.meta")
    if not meta.exists():
        return

    text = meta.read_text(encoding="utf-8")

    def patch_default_platform(match: re.Match[str]) -> str:
        body = re.sub(r"maxTextureSize: \d+", f"maxTextureSize: {max_size}", match.group(2))
        body = re.sub(r"textureCompression: \d+", "textureCompression: 1", body)
        return match.group(1) + body + match.group(3)

    text = re.sub(
        r"(- serializedVersion: 4\n    buildTarget: DefaultTexturePlatform\n)(.*?)(\n  - serializedVersion: 4|\n  spriteSheet:)",
        patch_default_platform,
        text,
        flags=re.S,
    )
    text = re.sub(r"(\n    aniso: )\d+", rf"\g<1>{anisotropy}", text)

    meta.write_text(text, encoding="utf-8", newline="\n")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--size", type=int, default=512)
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT)
    args = parser.parse_args()

    size = args.size
    args.out.mkdir(parents=True, exist_ok=True)
    print(f"Generating {size}x{size} seamless snow textures in {args.out}")

    height = normal_height(size, seed=1101)
    outputs = [
        ("T_Normal.png", height_to_normal(height, slope_scale=4.0)),
        ("T_Snow.png", deep_snow(size, seed=1101)),
        ("T_Grass.png", packed_snow(size, seed=2202)),
        ("T_Rock.png", slope_snow_rock(size, seed=3303)),
        ("T_Variation.png", drifted_variation(size, seed=4404)),
        ("T_Noise.png", noise_mask(size, seed=5505)),
    ]

    for name, image in outputs:
        path = args.out / name
        save_png(path, image)
        patch_meta(path, max_size=size, anisotropy=4)


if __name__ == "__main__":
    main()
