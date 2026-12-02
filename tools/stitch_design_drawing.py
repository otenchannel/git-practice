# -*- coding: utf-8 -*-
"""設計図(歴彩館アーカイブの公開画像)の左右2枚をつなぎ、紙の範囲で切り出す。Unityの重ね合わせ用のPNGと、メタ情報(JSON)を出す。
使い方: python3 stitch_design_drawing.py <左半分.jpg> <右半分.jpg> <出力フォルダ> [--crop x0 y0 x1 y1] [--px-per-cm 22.5]
前提: 左半分=淀川側(物差し0〜25cm)、右半分=東側(物差し25cm〜)。重なりは約4cm。
画像は歴彩館の資料(出典表示が必要)。出力は公開リポジトリに入れない。必要: opencv-python-headless, numpy, scipy, pillow"""
import argparse, json, os
import cv2, numpy as np
from scipy import ndimage as ndi

ap = argparse.ArgumentParser()
ap.add_argument('left'); ap.add_argument('right'); ap.add_argument('outdir')
ap.add_argument('--crop', type=int, nargs=4, default=[225, 92, 1295, 1168])
ap.add_argument('--px-per-cm', type=float, default=22.5, help='つないだ画像での物差しの目盛り(左の拡大率を基準)')
ap.add_argument('--ken-m', type=float, default=1.97, help='1間の長さ[m](暫定: 市の資料の換算)')
a = ap.parse_args()
L = cv2.imread(a.left); R = cv2.imread(a.right)
gl = cv2.cvtColor(L, cv2.COLOR_BGR2GRAY); gr = cv2.cvtColor(R, cv2.COLOR_BGR2GRAY)
ml = np.zeros_like(gl); ml[:1100, 480:] = 255; mr = np.zeros_like(gr); mr[:1100, :320] = 255
orb = cv2.ORB_create(4000); kl, dl = orb.detectAndCompute(gl, ml); kr, dr = orb.detectAndCompute(gr, mr)
ms = sorted(cv2.BFMatcher(cv2.NORM_HAMMING, crossCheck=True).match(dl, dr), key=lambda m: m.distance)[:200]
src = np.float32([kr[m.trainIdx].pt for m in ms]); dst = np.float32([kl[m.queryIdx].pt for m in ms])
A, inl = cv2.estimateAffinePartial2D(src, dst, ransacReprojThreshold=3.0)
assert A is not None and inl.sum() >= 15, 'つなぎ合わせに失敗(特徴点が足りない)'
res = np.linalg.norm((src[inl.ravel() == 1] @ A[:, :2].T + A[:, 2]) - dst[inl.ravel() == 1], axis=1)
H, W = L.shape[:2]; CW, CH = W + 800, H + 80
A3 = A.copy(); A3[1, 2] += 40
wr = cv2.warpAffine(R, A3, (CW, CH), borderValue=(255, 255, 255))
cv = np.full((CH, CW, 3), 255, np.uint8); cv[40:40 + H, :W] = L
ov = (wr != 255).any(axis=2); wl = np.zeros((CH, CW), bool); wl[40:40 + H, :W] = True
out = cv.copy(); out[ov & ~wl] = wr[ov & ~wl]
both = ov & wl; out[both] = ((cv[both].astype(int) + wr[both].astype(int)) // 2).astype(np.uint8)
x0, y0, x1, y1 = a.crop
crop = out[y0:y1, x0:x1]
os.makedirs(a.outdir, exist_ok=True)
cv2.imwrite(os.path.join(a.outdir, 'kuzuha_design_drawing.png'), crop)
# 番所(橙の塗り)の重心を、位置合わせの基準点(pivot)にする。重なり部分は平均で色が薄まるため、右半分の元画像で検出して変換する
rb, rg, rr = R[..., 0].astype(int), R[..., 1].astype(int), R[..., 2].astype(int)
m = (rr > 225) & (rg > 150) & (rg < 215) & (rb < 90); m[1100:] = False; m[:, 400:] = False  # 右半分の色見本の橙(x>400)は除く
lab, n = ndi.label(ndi.binary_dilation(m, iterations=2)); sizes = ndi.sum(m, lab, range(1, n + 1))
k = int(np.argmax(sizes)) + 1; ys, xs = np.where((lab == k) & m)
cx, cy = float(xs.mean()), float(ys.mean())
px_ = A3[0, 0] * cx + A3[0, 1] * cy + A3[0, 2] - x0; py_ = A3[1, 0] * cx + A3[1, 1] * cy + A3[1, 2] - y0
pivot = [round(px_, 1), round(py_, 1)]
cm_per_px = 1 / a.px_per_cm
mpp = cm_per_px * 10 / 3.0303 * a.ken_m  # 1分(3.03mm)=1間 と仮定
meta = dict(width_px=int(crop.shape[1]), height_px=int(crop.shape[0]), pivot_px=pivot, banjo_orange_px=int(len(xs)),
            px_per_cm=a.px_per_cm, ken_m=a.ken_m, meters_per_pixel=round(mpp, 4), assumption='1分=1間、1間=ken_m。どちらも暫定',
            stitch=dict(inliers=int(inl.sum()), residual_mean_px=round(float(res.mean()), 2), residual_max_px=round(float(res.max()), 2), right_scale=round(float(np.hypot(A[0, 0], A[1, 0])), 4)),
            credit='京都府立京都学・歴彩館歴史資料アーカイブより(画像を結合・切り出し)')
json.dump(meta, open(os.path.join(a.outdir, 'design_drawing_meta.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print(json.dumps(meta, ensure_ascii=False, indent=1))
