# -*- coding: utf-8 -*-
"""体験の経路(実際の台場内の通路だけを通る)を、モデルの平面図から求め、route.json を出す。
使い方: python3 make_route.py <kuzuha_provisional.obj> <平面図.png> <out_dir> [--start E,N] [--end E,N]
  既定: 南の土橋の手前 → 南虎口 → 構内 → 北虎口1 → 北土橋1の先
歩ける所: 土塁・堀・川・建物・門の柱や石積みの外。土橋(桃色)の上は歩ける。
出力: route.json(waypoints: e, n, hw[歩ける幅の半分 m])、route_preview.png。※ 暫定の経路。通路の根拠は、案内板の京街道の説明と、モデルの平面図
注意: route.json は、市の資料から起こしたモデルに由来するので、公開リポジトリには入れない"""
import argparse, heapq, json, math, os
import numpy as np, cv2

ap = argparse.ArgumentParser()
ap.add_argument('obj'); ap.add_argument('plan'); ap.add_argument('outdir')
ap.add_argument('--start', default='7.4,-58.3'); ap.add_argument('--end', default='21.8,58.0')
ap.add_argument('--via', default='15,0', help='途中で通る点(東,北)を;でつなぐ。既定は、番所のそば(京街道が番所の前を通る)')
ap.add_argument('--res', type=float, default=0.5)
ap.add_argument('--polyline', default='', help='手描きの経路(東,北を;でつなぐ)。指定すると、自動探索のかわりにこの折れ線を使い、歩ける範囲かだけ検査する')
a = ap.parse_args()
res = a.res
# --- OBJ: 地形の範囲と、立体の足元 ---
V, grp, G = [], None, {}
for l in open(a.obj, encoding='utf-8'):
    if l.startswith('g '): grp = l[2:].strip(); G[grp] = []
    elif l.startswith('v '):
        x, y, z = [float(t) for t in l.split()[1:]]; G[grp].append((-x, z, y))
T = np.array(G['site_terrain']); emin, emax, nmin, nmax = T[:, 0].min(), T[:, 0].max(), T[:, 1].min(), T[:, 1].max()
nx = int((emax - emin) / res) + 1; ny = int((nmax - nmin) / res) + 1
def to_px(e, n): return int(round((e - emin) / res)), int(round((nmax - n) / res))
def to_en(x, y): return emin + x * res, nmax - y * res
tex = cv2.resize(cv2.imread(a.plan), (nx, ny), interpolation=cv2.INTER_NEAREST)
def near(col, tol=45): return (np.abs(tex.astype(int) - np.array(col)).sum(2) < tol)
earth = near((40, 160, 240)); moat = near((208, 136, 56)); river = near((176, 152, 136)); pink = near((153, 115, 217), 70)
block = (earth | moat | river) & ~pink
deck = np.zeros((ny, nx), bool)
# 立体(建物・門の柱や石積み・井戸・砲台)の足元を、障害物にする(平面の凸包)
for name, pts in G.items():
    if name in ('site_terrain', 'site_base') or not pts: continue
    if name.endswith('_deck'):   # 橋の盛り土の上は、通れる
        P = np.array(pts)[:, :2]; hull = cv2.convexHull(np.array([to_px(e, n) for e, n in P], np.int32)); m = np.zeros((ny, nx), np.uint8); cv2.fillConvexPoly(m, hull, 1); deck |= m.astype(bool); continue
    if name.endswith('_beam'): continue   # 門の冠木(頭の上)は、通れる
    P = np.array(pts)[:, :2]; ptspx = np.array([to_px(e, n) for e, n in P], np.int32)
    hull = cv2.convexHull(ptspx); m = np.zeros((ny, nx), np.uint8); cv2.fillConvexPoly(m, hull, 1)
    block |= m.astype(bool)
block &= ~deck
dist = cv2.distanceTransform((~block).astype(np.uint8), cv2.DIST_L2, 5) * res   # 障害物までの距離[m]
clear = 0.6                                                                      # 体の余白
walk = dist > clear
def astar(sx, sy, ex, ey):
    INF = 1e18; g = np.full((H, W), INF); prev = {}
    pq = [(0.0, sx, sy)]; g[sy, sx] = 0.0
    nb = [(1, 0, 1), (-1, 0, 1), (0, 1, 1), (0, -1, 1), (1, 1, 1.414), (-1, 1, 1.414), (1, -1, 1.414), (-1, -1, 1.414)]
    while pq:
        f, x, y = heapq.heappop(pq)
        if (x, y) == (ex, ey): break
        if f - math.hypot(x - ex, y - ey) > g[y, x] + 1e-6: continue
        for dx, dy, w in nb:
            nx_, ny_ = x + dx, y + dy
            if not (0 <= nx_ < W and 0 <= ny_ < H) or not walk[ny_, nx_]: continue
            ng = g[y, x] + w * 0.5 * (cost[y, x] + cost[ny_, nx_])
            if ng < g[ny_, nx_]:
                g[ny_, nx_] = ng; prev[(nx_, ny_)] = (x, y); heapq.heappush(pq, (ng + math.hypot(nx_ - ex, ny_ - ey), nx_, ny_))
    assert (ex, ey) in prev or (sx, sy) == (ex, ey), '経路が見つからない(通路がつながっていない)'
    path = [(ex, ey)]
    while path[-1] != (sx, sy): path.append(prev[path[-1]])
    path.reverse(); return path

H, W = walk.shape
cost = 1.0 + 12.0 * np.exp(-np.clip(dist - clear, 0, None) / 1.2)
stops = [a.start] + ([t for t in a.via.split(';') if t] if a.via else []) + [a.end]
stops_px = [to_px(*[float(t) for t in st.split(',')]) for st in stops]
for st, (x, y) in ([] if a.polyline else zip(stops, stops_px)): print('NG' if not walk[y, x] else 'ok', st)
path = []
if a.polyline:
    pl = [to_px(*[float(t) for t in q.split(',')]) for q in a.polyline.split(';') if q]
    for (x0, y0), (x1, y1) in zip(pl[:-1], pl[1:]):
        k = max(abs(x1 - x0), abs(y1 - y0), 1)
        for i in range(k + (0 if path or False else 1)):
            path.append((x0 + (x1 - x0) * i / k, y0 + (y1 - y0) * i / k))
    path.append(pl[-1])
    bad = [(round(to_en(x, y)[0], 1), round(to_en(x, y)[1], 1)) for x, y in path if not walk[int(round(y)), int(round(x))]]
    print('歩けない点(余白%.1f m未満): %d / %d' % (clear, len(bad), len(path)), bad[::6][:12])
else:
  for (x0, y0), (x1, y1) in zip(stops_px[:-1], stops_px[1:]):
    seg = astar(x0, y0, x1, y1); path += seg if not path else seg[1:]
pts = np.array(path, np.float32)
# 単純化(許容0.7 m)し、最大間隔を12 mにする
simp = cv2.approxPolyDP(pts.reshape(-1, 1, 2), 0.7 / res, False).reshape(-1, 2)
wp = []
for i, (x, y) in enumerate(simp):
    if i > 0:
        px_, py_ = simp[i - 1]; d = math.hypot(x - px_, y - py_) * res
        for k in range(1, int(d // 12) + 1):
            t = k * 12 / d; wp.append((px_ + (x - px_) * t, py_ + (y - py_) * t))
    wp.append((x, y))
out = []
for x, y in wp:
    e, n = to_en(x, y); hw = float(np.clip(dist[int(round(y)), int(round(x))] - 0.3, 1.0, 3.0))
    out.append(dict(e=round(e, 2), n=round(n, 2), hw=round(hw, 2)))
length = sum(math.hypot(out[i + 1]['e'] - out[i]['e'], out[i + 1]['n'] - out[i]['n']) for i in range(len(out) - 1))
os.makedirs(a.outdir, exist_ok=True)
json.dump(dict(version=1, note='暫定の経路(実際の台場内の通路だけ)。平面図と立体の足元から自動で求めた', length_m=round(length, 1), waypoints=out),
          open(os.path.join(a.outdir, 'route.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
vis = tex.copy(); vis[block & ~earth & ~moat & ~river] = (90, 60, 160)
for i in range(len(out) - 1):
    cv2.line(vis, to_px(out[i]['e'], out[i]['n']), to_px(out[i + 1]['e'], out[i + 1]['n']), (0, 0, 255), 2)
for w_ in out: cv2.circle(vis, to_px(w_['e'], w_['n']), 4, (0, 255, 0), -1)
cv2.imwrite(os.path.join(a.outdir, 'route_preview.png'), vis)
print('waypoints', len(out), 'length %.1f m' % length, 'hw range', min(w['hw'] for w in out), max(w['hw'] for w in out))
