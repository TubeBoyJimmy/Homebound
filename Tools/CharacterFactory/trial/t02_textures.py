# -*- coding: utf-8 -*-
"""
第 1 步 A 案試作：用程式畫臉的貼圖（F1、F2、F3）和衣服的色票（Agent 自製，不用外部美術）。

臉的貼圖座標：t01 給頭部正面的面做「正面平面投影」的 UV：
  u = 0.5 + x / W，v = 0.5 + (z - zc) / W（x、z 是 Blender 世界座標，公尺；角色面向 -Y；W = 0.24）。
  所以這裡直接用「公尺」在正面視圖上畫五官，位置取自 t01 量到的眼睛開口、嘴、鼻尖。
  貼圖其他地方都是膚色（身體其他部分的 UV 縮到左下角的純膚色）。
  F3 另外在右上角畫眼球的虹膜（MPFB 低面數眼球的 UV 由 t01 投影到那一塊）。

畫法：每個形狀算「到邊界的距離」，邊緣 1 像素做抗鋸齒。顏色都是 sRGB。
F1：動漫風（上眼線、眼白、虹膜、瞳孔、高光、下眼線、雙眼皮線、眉毛、鼻子的一筆、嘴的一筆）；
    成年人的比例：眼睛不放大、虹膜不超過眼睛高度、男性眼睛更細、眉毛較粗直，45 歲加一條很淡的下眼瞼線。
F2：極簡（上眼線一筆、小小的黑眼珠、眉毛一筆；沒有嘴和鼻子）。
F3：只畫淡淡的眉毛；眼睛是 MPFB 的立體眼球（虹膜畫在右上角），鼻子、嘴靠臉的立體形狀和卡通著色。

本檔只被 t01_build_character.py 匯入使用（在 Blender 裡執行，需要 numpy）。
"""

import math
import os

import numpy as np
import bpy

import cf_trial_common as T


def rgb(h):
    return np.array(T.hex_rgb(h), dtype=np.float64)


def lerp(a, b, t):
    return a + (b - a) * t


# ---------------------------------------------------------------------------
# 畫布（單位：公尺；列 = v（z 由下往上）、欄 = u（x 由左往右，正面視圖））
# ---------------------------------------------------------------------------
class Canvas:
    def __init__(self, n, W, zc, base):
        self.n, self.W, self.zc = n, W, zc
        c = (np.arange(n) + 0.5) / n
        self.xs = (c - 0.5) * W
        self.zs = zc + (c - 0.5) * W
        self.px = W / n
        self.img = np.empty((n, n, 3), dtype=np.float64)
        self.img[:] = base

    def window(self, x0, x1, z0, z1):
        i0 = max(0, int((x0 + self.W / 2) / self.px) - 2)
        i1 = min(self.n, int((x1 + self.W / 2) / self.px) + 3)
        j0 = max(0, int((z0 - self.zc + self.W / 2) / self.px) - 2)
        j1 = min(self.n, int((z1 - self.zc + self.W / 2) / self.px) + 3)
        X, Z = np.meshgrid(self.xs[i0:i1], self.zs[j0:j1])
        return (slice(j0, j1), slice(i0, i1)), X, Z

    def paint(self, sl, cov, color, alpha=1.0):
        cov = np.clip(cov, 0.0, 1.0) * alpha
        region = self.img[sl]
        self.img[sl] = region * (1 - cov[..., None]) + np.asarray(color)[None, None, :] * cov[..., None]

    def multiply(self, sl, cov, factor):
        cov = np.clip(cov, 0.0, 1.0)
        region = self.img[sl]
        self.img[sl] = region * (1 - cov[..., None] * (1 - factor))

    def cov(self, d):
        return np.clip(0.5 - d / self.px, 0.0, 1.0)


def bezier(p0, p1, p2, p3, n=32):
    t = np.linspace(0, 1, n)[:, None]
    p0, p1, p2, p3 = (np.array(p, dtype=np.float64) for p in (p0, p1, p2, p3))
    return ((1 - t) ** 3) * p0 + 3 * ((1 - t) ** 2) * t * p1 + 3 * (1 - t) * t * t * p2 + (t ** 3) * p3


def stroke_sdf(X, Z, pts, widths):
    """折線（pts: N×2，公尺）到點的距離減去半寬（widths: N，公尺）。"""
    d = np.full(X.shape, 1e9)
    for k in range(len(pts) - 1):
        a, b = pts[k], pts[k + 1]
        ab = b - a
        L2 = float(ab @ ab) or 1e-12
        h = np.clip(((X - a[0]) * ab[0] + (Z - a[1]) * ab[1]) / L2, 0, 1)
        dx, dz = X - (a[0] + ab[0] * h), Z - (a[1] + ab[1] * h)
        w = widths[k] + (widths[k + 1] - widths[k]) * h
        d = np.minimum(d, np.sqrt(dx * dx + dz * dz) - w / 2)
    return d


def ellipse_sdf(X, Z, cx, cz, a, b):
    q = np.sqrt(((X - cx) / a) ** 2 + ((Z - cz) / b) ** 2)
    return (q - 1.0) * min(a, b)


def curve_z_at(pts, s):
    """曲線（依 x 遞增的點）在 s 處的 z（線性內插）；超出範圍回傳 nan。"""
    xs, zs = pts[:, 0], pts[:, 1]
    order = np.argsort(xs)
    out = np.interp(s, xs[order], zs[order], left=np.nan, right=np.nan)
    return out


# ---------------------------------------------------------------------------
# 五官（眼睛座標：s 往太陽穴為正、t 往上為正，單位公分；畫的時候換成世界座標）
# ---------------------------------------------------------------------------
def to_world(eye, side, pts_cm):
    ex, ez = eye
    p = np.asarray(pts_cm, dtype=np.float64) * 0.01
    out = np.empty_like(p)
    out[:, 0] = ex + side * p[:, 0]
    out[:, 1] = ez + p[:, 1]
    return out


EYE_DESIGNS = {
    # 女：杏仁眼、上眼線外側略粗加一點眼尾；虹膜不大（成年人的比例）
    "F": {
        "upper": [(-1.15, -0.05), (-0.62, 0.60), (0.75, 0.74), (1.55, 0.14)],
        "lower": [(-1.10, -0.10), (-0.45, -0.52), (0.80, -0.58), (1.50, 0.06)],
        "lash_w": (0.09, 0.24, 0.30), "flick": [(1.50, 0.12), (1.80, 0.30)],
        "iris": (0.05, 0.02, 0.50, 0.60), "pupil": (0.05, 0.06, 0.19, 0.26),
        "crease": [(-0.65, 0.92), (0.10, 1.22), (1.00, 1.16), (1.55, 0.62)],
        "brow": [(-1.05, 1.95), (-0.20, 2.30), (0.90, 2.35), (1.80, 1.92)], "brow_w": (0.15, 0.06),
        "under_line": None,
    },
    # 男（45 歲）：眼睛較細、虹膜較小、沒有眼尾；眉毛粗而直、離眼睛近；很淡的下眼瞼線
    "M": {
        "upper": [(-1.25, -0.02), (-0.62, 0.46), (0.80, 0.52), (1.55, 0.06)],
        "lower": [(-1.20, -0.06), (-0.50, -0.40), (0.80, -0.44), (1.50, 0.03)],
        "lash_w": (0.08, 0.17, 0.19), "flick": None,
        "iris": (0.00, 0.00, 0.43, 0.47), "pupil": (0.00, 0.03, 0.16, 0.19),
        "crease": [(-0.70, 0.78), (0.10, 0.98), (1.00, 0.95), (1.55, 0.48)],
        "brow": [(-1.15, 1.58), (-0.30, 1.86), (0.90, 1.86), (1.80, 1.55)], "brow_w": (0.25, 0.13),
        "under_line": [(-0.70, -0.78), (0.10, -0.86), (0.90, -0.80), (1.30, -0.60)],
    },
}


def draw_eye_f1(cv, eye, side, d, colors):
    up = to_world(eye, side, bezier(*d["upper"]) * 1.0)
    lo = to_world(eye, side, bezier(*d["lower"]) * 1.0)
    xs = np.concatenate([up[:, 0], lo[:, 0]])
    zs = np.concatenate([up[:, 1], lo[:, 1]])
    sl, X, Z = cv.window(xs.min() - 0.006, xs.max() + 0.006, zs.min() - 0.004, zs.max() + 0.012)
    # 眼白：在下眼瞼之上、上眼瞼之下
    S = (X - eye[0]) * side
    zu = curve_z_at(np.column_stack([(up[:, 0] - eye[0]) * side, up[:, 1]]), S)
    zl = curve_z_at(np.column_stack([(lo[:, 0] - eye[0]) * side, lo[:, 1]]), S)
    inside = np.where(np.isnan(zu) | np.isnan(zl), 1e9, np.maximum(Z - zu, zl - Z))
    white = cv.cov(inside)
    cv.paint(sl, white, colors["white"])
    # 虹膜（被眼白的形狀裁掉）
    ix, iz, ia, ib = d["iris"]
    icx, icz = eye[0] + side * ix * 0.01, eye[1] + iz * 0.01
    iris = cv.cov(ellipse_sdf(X, Z, icx, icz, ia * 0.01, ib * 0.01)) * white
    # 虹膜上半部較深（上眼瞼的陰影）
    tgrad = np.clip((Z - (icz - ib * 0.01)) / (2 * ib * 0.01), 0, 1)
    iris_col = colors["iris"]
    cv.paint(sl, iris, iris_col)
    cv.multiply(sl, iris * tgrad, 0.55)
    ring = cv.cov(np.abs(ellipse_sdf(X, Z, icx, icz, ia * 0.01, ib * 0.01)) - 0.0004) * white
    cv.paint(sl, ring, colors["iris_dark"], 0.8)
    px_, pz_, pa, pb = d["pupil"]
    pupil = cv.cov(ellipse_sdf(X, Z, eye[0] + side * px_ * 0.01, eye[1] + pz_ * 0.01, pa * 0.01, pb * 0.01)) * white
    cv.paint(sl, pupil, colors["pupil"])
    # 上眼瞼下面一條陰影（上眼線往下 1.6 公釐以內）
    shadow = cv.cov((zu - 0.0016) - Z) * white
    cv.multiply(sl, np.nan_to_num(shadow), 0.86)
    # 高光
    hx, hz = eye[0] + side * (ix - 0.17) * 0.01, eye[1] + (iz + 0.25) * 0.01
    cv.paint(sl, cv.cov(ellipse_sdf(X, Z, hx, hz, 0.0013, 0.0011)) * white, colors["white"])
    cv.paint(sl, cv.cov(ellipse_sdf(X, Z, eye[0] + side * (ix + 0.22) * 0.01, eye[1] + (iz - 0.24) * 0.01, 0.0005, 0.0005)) * white, colors["white"], 0.9)
    # 上眼線（內側細、外側粗）
    w0, w1, w2 = d["lash_w"]
    n = len(up)
    widths = np.concatenate([np.linspace(w0, w1, n // 2), np.linspace(w1, w2, n - n // 2)]) * 0.01
    cv.paint(sl, cv.cov(stroke_sdf(X, Z, up, widths)), colors["line"])
    if d["flick"]:
        fl = to_world(eye, side, d["flick"])
        sl2, X2, Z2 = cv.window(fl[:, 0].min() - 0.004, fl[:, 0].max() + 0.004, fl[:, 1].min() - 0.004, fl[:, 1].max() + 0.004)
        cv.paint(sl2, cv.cov(stroke_sdf(X2, Z2, fl, np.array([w2 * 0.8, 0.03]) * 0.01)), colors["line"])
    # 下眼線（只畫外側一段，細）
    mask_out = (np.column_stack([(lo[:, 0] - eye[0]) * side, lo[:, 1]])[:, 0] > 0.3 * 0.01)
    lo_out = lo[mask_out]
    if len(lo_out) > 1:
        cv.paint(sl, cv.cov(stroke_sdf(X, Z, lo_out, np.full(len(lo_out), 0.055 * 0.01))), colors["line_soft"], 0.85)
    # 雙眼皮線
    cr = to_world(eye, side, bezier(*d["crease"]))
    sl3, X3, Z3 = cv.window(cr[:, 0].min() - 0.003, cr[:, 0].max() + 0.003, cr[:, 1].min() - 0.003, cr[:, 1].max() + 0.003)
    cv.paint(sl3, cv.cov(stroke_sdf(X3, Z3, cr, np.full(len(cr), 0.04 * 0.01))), colors["crease"], 0.65)
    if d["under_line"]:
        ul = to_world(eye, side, bezier(*d["under_line"]))
        sl4, X4, Z4 = cv.window(ul[:, 0].min() - 0.003, ul[:, 0].max() + 0.003, ul[:, 1].min() - 0.003, ul[:, 1].max() + 0.003)
        cv.paint(sl4, cv.cov(stroke_sdf(X4, Z4, ul, np.full(len(ul), 0.035 * 0.01))), colors["crease"], 0.35)


def draw_eye_f2(cv, eye, side, d, colors):
    up = to_world(eye, side, bezier(*d["upper"]) * np.array([0.85, 0.9]))
    sl, X, Z = cv.window(up[:, 0].min() - 0.006, up[:, 0].max() + 0.006, up[:, 1].min() - 0.008, up[:, 1].max() + 0.004)
    cv.paint(sl, cv.cov(stroke_sdf(X, Z, up, np.full(len(up), 0.16 * 0.01))), colors["line"])
    ix, iz, ia, ib = d["iris"]
    cv.paint(sl, cv.cov(ellipse_sdf(X, Z, eye[0] + side * ix * 0.01, eye[1] + (iz - 0.12) * 0.01, 0.24 * 0.01 * (ia / 0.5), 0.30 * 0.01 * (ib / 0.6))), colors["line"])


def draw_brow(cv, eye, side, d, colors, width_scale=1.0):
    br = to_world(eye, side, bezier(*d["brow"]))
    sl, X, Z = cv.window(br[:, 0].min() - 0.004, br[:, 0].max() + 0.004, br[:, 1].min() - 0.004, br[:, 1].max() + 0.004)
    w0, w1 = d["brow_w"]
    widths = np.linspace(w0, w1, len(br)) * 0.01 * width_scale
    cv.paint(sl, cv.cov(stroke_sdf(X, Z, br, widths)), colors["brow"])


def draw_nose(cv, nose, who, colors):
    nx, nz = nose
    s = 1.0 if who == "M" else 0.8
    pts = np.array([[nx + 0.10 * 0.01 * s, nz - 0.28 * 0.01 * s], [nx + 0.32 * 0.01 * s, nz - 0.10 * 0.01 * s]])
    sl, X, Z = cv.window(pts[:, 0].min() - 0.003, pts[:, 0].max() + 0.003, pts[:, 1].min() - 0.003, pts[:, 1].max() + 0.003)
    cv.paint(sl, cv.cov(stroke_sdf(X, Z, pts, np.array([0.07, 0.04]) * 0.01)), colors["nose"], 0.8)


def draw_mouth(cv, mouth, who, colors):
    mx, mz = mouth
    half = 1.05 if who == "M" else 0.85
    pts = bezier((-half, 0.0), (-half * 0.4, 0.05), (half * 0.4, 0.05), (half, 0.0))
    pts = np.column_stack([mx + pts[:, 0] * 0.01, mz + pts[:, 1] * 0.01])
    sl, X, Z = cv.window(pts[:, 0].min() - 0.004, pts[:, 0].max() + 0.004, pts[:, 1].min() - 0.006, pts[:, 1].max() + 0.004)
    w = np.concatenate([np.linspace(0.03, 0.075, 16), np.linspace(0.075, 0.03, 16)]) * 0.01
    cv.paint(sl, cv.cov(stroke_sdf(X, Z, pts, w)), colors["mouth"])
    if who == "M":
        lip = np.array([[mx - 0.30 * 0.01, mz - 0.55 * 0.01], [mx + 0.30 * 0.01, mz - 0.55 * 0.01]])
        cv.paint(sl, cv.cov(stroke_sdf(X, Z, lip, np.array([0.05, 0.05]) * 0.01)), colors["nose"], 0.35)
    else:
        # 下唇淡淡的顏色
        cv.paint(sl, cv.cov(ellipse_sdf(X, Z, mx, mz - 0.22 * 0.01, 0.55 * 0.01, 0.16 * 0.01)), colors["lip"], 0.35)


def face_colors(spec):
    skin = rgb(spec["skin"]["lit"])
    hair = rgb(spec["hair_color"]["lit"])
    return {
        "skin": skin,
        "white": rgb("#fbf8f4"),
        "iris": rgb(spec["iris"]),
        "iris_dark": rgb(spec["iris"]) * 0.45,
        "pupil": rgb("#140d0b"),
        "line": rgb("#2a1c18"),
        "line_soft": rgb("#5a3d33"),
        "crease": rgb("#8f6150"),
        "brow": np.clip(hair * 1.15 + 0.03, 0, 1),
        "nose": rgb(spec["skin"]["shade"]) * 0.82,
        "mouth": rgb("#9a5a50") if spec["gender"] < 0.5 else rgb("#875a4f"),
        "lip": rgb("#d9837a"),
    }


def save_png(arr_rgb, path):
    """arr_rgb：列 0 是貼圖最下面（v=0）；存成 PNG（Blender 的像素順序也是由下往上）。"""
    h, w, _ = arr_rgb.shape
    rgba = np.ones((h, w, 4), dtype=np.float32)
    rgba[..., :3] = np.clip(arr_rgb, 0, 1)
    name = os.path.splitext(os.path.basename(path))[0]
    img = bpy.data.images.get(name)
    if img is not None:
        bpy.data.images.remove(img)
    img = bpy.data.images.new(name, w, h, alpha=False)
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save()
    return path


def face_texture(spec, lm, mapping, style, eye_atlas=None):
    who = "F" if spec["gender"] < 0.5 else "M"
    colors = face_colors(spec)
    cv = Canvas(T.FACE_TEX_PX, mapping["W"], mapping["zc"], colors["skin"])
    d = EYE_DESIGNS[who]
    eyes = [((lm["eye_r"][0], lm["eye_r"][2]), -1.0), ((lm["eye_l"][0], lm["eye_l"][2]), 1.0)]
    if style == "F1":
        for eye, side in eyes:
            draw_eye_f1(cv, eye, side, d, colors)
            draw_brow(cv, eye, side, d, colors)
        draw_nose(cv, (lm["nose_tip"][0], lm["nose_tip"][2]), who, colors)
        draw_mouth(cv, (lm["mouth"][0], lm["mouth"][2]), who, colors)
    elif style == "F2":
        for eye, side in eyes:
            draw_eye_f2(cv, eye, side, d, colors)
            draw_brow(cv, eye, side, d, colors, width_scale=0.6)
    elif style == "F3":
        for eye, side in eyes:
            draw_brow(cv, eye, side, d, colors, width_scale=0.75)
        if eye_atlas:
            draw_eye_atlas(cv, spec, colors)
    else:
        raise ValueError(style)
    return cv.img


def draw_eye_atlas(cv, spec, colors):
    """臉部貼圖右上角：眼球的正面投影（中心＝眼球最前面的點）。虹膜半徑 5.6 mm、瞳孔 2.4 mm。"""
    n = cv.n
    u0, v0, u1, v1 = T.EYE_ATLAS_RECT
    i0, i1, j0, j1 = int(u0 * n) - 4, int(u1 * n) + 4, int(v0 * n) - 4, int(v1 * n) + 4
    cu, cvv = (u0 + u1) / 2, (v0 + v1) / 2
    half = (u1 - u0) / 2
    R = 0.0125
    us = (np.arange(i0, i1) + 0.5) / n
    vs = (np.arange(j0, j1) + 0.5) / n
    U, V = np.meshgrid(us, vs)
    # 換回「離眼球最前點的公尺數」
    X = (U - cu) / half * R
    Z = (V - cvv) / half * R
    px = R / (half * n)
    sl = (slice(j0, j1), slice(i0, i1))
    region = np.empty((j1 - j0, i1 - i0, 3))
    region[:] = colors["white"]
    def cov(dd):
        return np.clip(0.5 - dd / px, 0, 1)[..., None]
    r = np.sqrt(X * X + Z * Z)
    iris = cov(r - 0.0056)
    region = region * (1 - iris) + colors["iris"] * iris
    shade = cov(-(Z - 0.0015)) * 0 + np.clip((Z + 0.0056) / 0.0112, 0, 1)[..., None]
    region = region * (1 - iris * shade * 0.4)
    ring = cov(np.abs(r - 0.0056) - 0.0004)
    region = region * (1 - ring * 0.8) + colors["iris_dark"] * ring * 0.8
    pupil = cov(r - 0.0024)
    region = region * (1 - pupil) + colors["pupil"] * pupil
    hl = cov(np.sqrt((X + 0.0018) ** 2 + (Z - 0.0022) ** 2) - 0.0011)
    region = region * (1 - hl) + colors["white"] * hl
    cv.img[sl] = region


def palette_texture(colors_by_class):
    g, c = T.PALETTE_GRID, T.PALETTE_CELL_PX
    img = np.empty((g * c, g * c, 3))
    img[:] = rgb(colors_by_class.get("suit", "#808080"))
    for cls, cell in T.PALETTE_CELLS.items():
        col = colors_by_class.get(cls, colors_by_class.get("suit"))
        cx, cy = cell % g, cell // g
        img[cy * c:(cy + 1) * c, cx * c:(cx + 1) * c] = rgb(col)
    return img


# 擁擠畫面用的換色（同一個試作角色複製幾個，換西裝和襯衫的顏色）
PALETTE_VARIANTS = {
    "F": [
        {},
        {"suit": "#4a4f57", "shirt": "#e8eef5", "lining": "#3a3e45"},
        {"suit": "#6b5f50", "shirt": "#f4efe6", "lining": "#4f463b"},
        {"suit": "#1d2433", "shirt": "#dfe6ee", "lining": "#171c28"},
    ],
    "M": [
        {},
        {"suit": "#1f2a44", "shirt": "#e6edf5", "tie": "#2f4a6b", "lining": "#18213a"},
        {"suit": "#4d5057", "shirt": "#f2f2ee", "tie": "#6b5a2f", "lining": "#3c3e44"},
        {"suit": "#3b3329", "shirt": "#e9e4da", "tie": "#22324a", "lining": "#2d271f"},
    ],
}


def write_all(spec, lm, mapping, eye_atlas, tex_dir):
    who = "F" if spec["gender"] < 0.5 else "M"
    out = {}
    for style in ("F1", "F2", "F3"):
        img = face_texture(spec, lm, mapping, style, eye_atlas=eye_atlas if style == "F3" else None)
        out["face_" + style] = save_png(img, os.path.join(tex_dir, "%s_Face_%s.png" % (spec["id"], style)))
    for i, change in enumerate(PALETTE_VARIANTS[who]):
        pal = dict(spec["palette"])
        pal.update(change)
        out["palette_v%d" % i] = save_png(palette_texture(pal), os.path.join(tex_dir, "%s_Palette_v%d.png" % (spec["id"], i)))
        out["palette_v%d_colors" % i] = pal
    return out
