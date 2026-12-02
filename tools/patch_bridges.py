# -*- coding: utf-8 -*-
"""土橋(堀を渡る盛り土)を、OBJに立体として足す。
背景: 土橋は、地形の「地面のまま」として表されており、周りの粗い三角形に引っ張られて、橋の上面が凹んでいた(2026-12-02 確認)。
やること: 平面図の画像(根拠色分けの地形テクスチャ)の桃色の長方形から、土橋の位置・向き・大きさを読み取り、
  橋の上面を、両端の地面の高さにそろえた直方体(底は堀の底より下)を、OBJの末尾に足す。
使い方: python3 patch_bridges.py <in.obj> <out.obj> <平面図.png> <material> [--ids bridge_S bridge_N1 bridge_N2]
  provisional の material は bridge_D、natural は nat_dirt。OBJは X=-東 で書かれている前提。
前提: テクスチャは、地形メッシュのUV(東西・南北に一次)で貼られた平面図。範囲は OBJ の site_terrain から求める。"""
import argparse, math
import numpy as np, cv2

ap = argparse.ArgumentParser()
ap.add_argument('obj_in'); ap.add_argument('obj_out'); ap.add_argument('plan'); ap.add_argument('material')
ap.add_argument('--gates', default='bridge_S:18.7,-37.1,208;bridge_N1:20.5,42.3,9.83;bridge_N2:62.5,39.4,9.83', help='橋のid:近くの虎口の座標(東,北)と、外向きの方位(度)。橋の割り当てと、橋の向きに使う')
ap.add_argument('--min-length', type=float, default=7.0, help='橋の最短の長さ[m]。平面図の桃色が、堀の幅より短い場合に、堀をまたぐ長さにする')
ap.add_argument('--min-width', type=float, default=3.5)
ap.add_argument('--pink', default='153,115,217', help='桃色(BGR)')
a = ap.parse_args()

lines = open(a.obj_in, encoding='utf-8').read().split('\n')
V, F, grp = [], [], None
for l in lines:
    if l.startswith('g '): grp = l[2:].strip()
    elif grp == 'site_terrain':
        if l.startswith('v '):
            x, y, z = [float(t) for t in l.split()[1:]]; V.append((-x, z, y))
        elif l.startswith('f '): F.append([int(t.split('/')[0]) - 1 for t in l.split()[1:]])
V = np.array(V); F = np.array(F)
emin, emax, nmin, nmax = V[:, 0].min(), V[:, 0].max(), V[:, 1].min(), V[:, 1].max()

def height_at(e, n):  # 地形の三角形から高さを引く
    P = V[:, :2]
    for tri in F:
        A, B, C = P[tri[0]], P[tri[1]], P[tri[2]]
        d = (B[1] - C[1]) * (A[0] - C[0]) + (C[0] - B[0]) * (A[1] - C[1])
        if abs(d) < 1e-9: continue
        w0 = ((B[1] - C[1]) * (e - C[0]) + (C[0] - B[0]) * (n - C[1])) / d
        w1 = ((C[1] - A[1]) * (e - C[0]) + (A[0] - C[0]) * (n - C[1])) / d
        w2 = 1 - w0 - w1
        if min(w0, w1, w2) >= -1e-6: return w0 * V[tri[0], 2] + w1 * V[tri[1], 2] + w2 * V[tri[2], 2]
    return float('nan')

tex = cv2.imread(a.plan); th, tw = tex.shape[:2]
col = np.array([int(t) for t in a.pink.split(',')])
mask = (np.abs(tex.astype(int) - col).sum(2) < 70).astype(np.uint8)
mask = cv2.morphologyEx(mask, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
n, lab, st, cen = cv2.connectedComponentsWithStats(mask, connectivity=8)
mpx_e = (emax - emin) / tw; mpx_n = (nmax - nmin) / th
rects = []
for i in range(1, n):
    if st[i, 4] < 40: continue
    ys, xs = np.where(lab == i)
    pts = np.stack([xs, ys], 1).astype(np.float32)
    (cx, cy), (w, h), ang = cv2.minAreaRect(pts)
    e = emin + (cx + 0.5) * mpx_e; no = nmax - (cy + 0.5) * mpx_n
    long_, short_ = max(w, h) * mpx_e, min(w, h) * mpx_e
    # 長軸の向き(東, 北)
    box = cv2.boxPoints(((cx, cy), (w, h), ang)); edges = [box[(k + 1) % 4] - box[k] for k in range(4)]
    ev = max(edges, key=lambda v: np.hypot(*v)); ux, uy = ev[0], -ev[1]; nn = math.hypot(ux, uy); ux, uy = ux / nn, uy / nn
    rects.append(dict(e=e, n=no, L=long_, W=short_, ux=ux, uy=uy, px=int(st[i, 4])))
gates = {}
for tok in a.gates.split(';'):
    k, c = tok.split(':'); ge, gn, gb = [float(t) for t in c.split(',')]; gates[k] = (ge, gn, gb)
used = set(); solids = []
for k, (ge, gn, gb) in gates.items():
    best = min((r for j, r in enumerate(rects) if j not in used), key=lambda r: math.hypot(r['e'] - ge, r['n'] - gn))
    used.add(rects.index(best)); r = dict(best)
    r['ux'], r['uy'] = math.sin(math.radians(gb)), math.cos(math.radians(gb))   # 橋の長軸 = 虎口の外向き
    r['L'] = max(r['L'], a.min_length); r['W'] = max(r['W'], a.min_width)
    # 上面: 長軸の両端の外側(橋の端から2 m)の地面の高さの平均
    ends = [height_at(r['e'] + s_ * (r['L'] / 2 + 2) * r['ux'], r['n'] + s_ * (r['L'] / 2 + 2) * r['uy']) for s_ in (-1, 1)]
    ends = [h for h in ends if h == h]
    top = float(np.mean(ends))
    # 底: 橋と、その両脇3 mの地形の最低より0.3 m下(堀の底まで届かせる)。ただし、上面より少なくとも1 m下
    low = []
    for t in np.linspace(-r['L'] / 2, r['L'] / 2, 11):
        for o in np.linspace(-(r['W'] / 2 + 3), r['W'] / 2 + 3, 9):
            h = height_at(r['e'] + t * r['ux'] - o * r['uy'], r['n'] + t * r['uy'] + o * r['ux'])
            if h == h: low.append(h)
    bottom = min(min(low) - 0.3, top - 1.0)
    print('%s: centre (%.1f, %.1f) L %.1f m W %.1f m axis bearing %.0f  deck top %.2f m  bottom %.2f m  (ends %s)' % (k, r['e'], r['n'], r['L'], r['W'], gb, top, bottom, [round(float(h), 2) for h in ends]))
    solids.append((k, r, top, bottom))

nv = sum(1 for l in lines if l.startswith('v '))
out = list(lines)
while out and out[-1] == '': out.pop()
for k, r, top, bottom in solids:
    hl, hw = r['L'] / 2, r['W'] / 2
    cs = [(-hl, -hw), (hl, -hw), (hl, hw), (-hl, hw)]
    verts = []
    for y in (bottom, top):
        for (t, o) in cs:
            e = r['e'] + t * r['ux'] - o * r['uy']; no = r['n'] + t * r['uy'] + o * r['ux']
            verts.append((-e, y, no))   # OBJは X=-東
    faces = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    ctr = np.mean(verts, axis=0)
    out += ['o %s_deck' % k, 'g %s_deck' % k, 'usemtl %s' % a.material]
    for v in verts: out.append('v %.2f %.2f %.2f' % v)
    for fa in faces:
        pts = np.array([verts[i] for i in fa]); nrm = np.zeros(3)
        for q in range(len(pts)):
            p, qq = pts[q], pts[(q + 1) % len(pts)]
            nrm += np.array([(p[1] - qq[1]) * (p[2] + qq[2]), (p[2] - qq[2]) * (p[0] + qq[0]), (p[0] - qq[0]) * (p[1] + qq[1])])
        if np.dot(nrm, pts.mean(axis=0) - ctr) < 0: fa = tuple(reversed(fa))
        out.append('f ' + ' '.join(str(nv + i + 1) for i in fa))
    nv += len(verts)
open(a.obj_out, 'w', encoding='utf-8', newline='').write('\n'.join(out) + '\n')
print('wrote', a.obj_out, 'bridges', len(solids))
