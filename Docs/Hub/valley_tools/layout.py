import json, re, math, heapq, random, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
SP = r'C:/Users/pontu/AppData/Local/Temp/claude/C--Windows-System32/1cd56831-f558-4954-b0e2-7444b88bc258/scratchpad/'
HS = r'C:/Users/pontu/AppData/Local/Temp/HubShots/'
OUT = r'C:/Users/pontu/Desktop/GameDev_repo/Dungeon-Game/Assets/_Game/Scripts/Editor/Hub/ValleyData.cs'
BSCALE = float(sys.argv[1]) if len(sys.argv) > 1 else 0.9      # Pyramid B scale relative to its original
random.seed(20261103)
H5 = np.loadtxt(SP + 'height5.csv', delimiter=',')
def gh(x, z):
    i = (x + 30) / 5; j = (z - 185) / 5
    if i < 0 or j < 0 or i > H5.shape[1] - 1 or j > H5.shape[0] - 1: return None
    i0 = int(min(H5.shape[1] - 2, math.floor(i))); j0 = int(min(H5.shape[0] - 2, math.floor(j)))
    fx = i - i0; fz = j - j0
    a, b, c, d = H5[j0, i0], H5[j0, i0 + 1], H5[j0 + 1, i0], H5[j0 + 1, i0 + 1]
    if min(a, b, c, d) < -900: return None
    return a * (1 - fx) * (1 - fz) + b * fx * (1 - fz) + c * (1 - fx) * fz + d * fx * fz
def slope(x, z, d=3.0):
    y = gh(x, z)
    if y is None: return 90
    m = 0
    for dx, dz in ((d, 0), (-d, 0), (0, d), (0, -d)):
        y2 = gh(x + dx, z + dz)
        if y2 is None: return 90
        m = max(m, math.degrees(math.atan2(abs(y2 - y), d)))
    return m
# REAL water: distance (m) to the rendered water surface, exported from Unity (ValleyBuilder.BuildWaterMask) at 1 m, origin (-80,150)
WD = np.loadtxt(r'C:/Users/pontu/Desktop/GameDev_repo/Dungeon-Game/Docs/Hub/valley_tools/water_dist.csv', delimiter=',')
def wd(x, z):
    ix = int(math.floor(x + 80)); iz = int(math.floor(z - 150))
    if ix < 0 or iz < 0 or ix >= WD.shape[1] or iz >= WD.shape[0]: return 99.0
    return float(WD[iz, ix])
RIV = [(-54, 393, 10), (-19, 361, 10), (15, 341, 10), (41, 319, 10), (63, 291, 33), (111, 271, 23), (153, 291, 16), (190, 288, 19), (216, 261, 14), (256, 233, 10)]
def seg_d(px, pz, ax, az, bx, bz):
    vx, vz = bx - ax, bz - az; L = vx * vx + vz * vz
    t = 0 if L == 0 else max(0, min(1, ((px - ax) * vx + (pz - az) * vz) / L))
    return math.hypot(px - ax - t * vx, pz - az - t * vz)
def river(px, pz):
    best = (1e9, 10)
    for k in range(len(RIV) - 1):
        a, b = RIV[k], RIV[k + 1]
        d = seg_d(px, pz, a[0], a[1], b[0], b[1])
        if d < best[0]: best = (d, (a[2] + b[2]) / 2)
    return best

# ------------------------------------------------------------------ fixed structures
# Pyramid B placement per scale (centre moves north a little when larger so the forecourt keeps its room)
BC = {0.76: (160, 402), 0.9: (160, 408)}[BSCALE]
k = BSCALE / 0.76
STAIR_FOOT = (BC[0] - 13.2 * k, BC[1] - 28.9 * k)          # measured at 0.76: (150,380) for centre (160,402)
ASC = (0.51, 0.86)                                            # stair ascent direction (unit-ish)
PORTAL = (STAIR_FOOT[0] - 3.6, STAIR_FOOT[1] - 6.0)
PBOT = (PORTAL[0] - 4.1, PORTAL[1] - 6.9)                      # stair bottom of the portal group
BRAD = 40 * k                                                  # keep-out radius around pyramid B's body
A_C = (36, 401); A_R = (27, 25)                                # keep-out half sizes for pyramid A
TOWER = (24, 271); RING = (103, 349); RING_R = 17.5
PAV = {'Archive': (36, 371, 90), 'Equipment': (130, 336, 0), 'Quest': (127, 356, 180), 'Social': (82, 370, 90)}
FOREC = (126, 331, 154, 353)
BRIDGES = {'B1': ((151, 264), (151, 318), 'timber'), 'B2': ((57, 338), (25, 296), 'timber'), 'B3': ((185, 317), (185, 260), 'rope')}

# ------------------------------------------------------------------ obstacles for path finding
def in_B(x, z, m=0):
    hw = 30.5 * k + m
    for yaw in (18, -18):
        th = math.radians(yaw); c, s_ = math.cos(th), math.sin(th)
        lx = (x - BC[0]) * c - (z - BC[1]) * s_; lz = (x - BC[0]) * s_ + (z - BC[1]) * c
        if abs(lx) < hw and abs(lz) < hw: return True
    return False
def blocked_for_path(x, z):
    if abs(x - A_C[0]) < A_R[0] and abs(z - A_C[1]) < A_R[1]: return True
    if in_B(x, z, 2): return True
    if math.hypot(x - TOWER[0], z - TOWER[1]) < 19: return True
    if math.hypot(x - RING[0], z - RING[1]) < RING_R + 1: return True
    if math.hypot(x - 114, z - 409) < 7: return True
    for n, (px, pz, y) in PAV.items():
        if abs(x - px) < 7 and abs(z - pz) < 7: return True
    return False
def near_bridge(x, z, r=6.0):
    return any(seg_d(x, z, *BRIDGES[b][0], *BRIDGES[b][1]) < r for b in BRIDGES)
def in_water(x, z, extra=2.0):
    return wd(x, z) < max(extra, 0.01) and not near_bridge(x, z, 6.0)
PATH_MARGIN = 3.0
NX, NZ, CS = 109, 111, 2.5
def cell_xz(i, j): return (-30 + i * CS, 185 + j * CS)
def astar(a, b, wmax=26, avoid_bridges=True):
    def cost(x, z):
        y = gh(x, z)
        if y is None: return None
        s = slope(x, z, 2.5)
        if s > wmax: return None
        if in_water(x, z, PATH_MARGIN): return None
        if wd(x, z) < 6: pass
        if blocked_for_path(x, z): return None
        return 1 + (s / 9) ** 3
    sx, sz = int(round((a[0] + 30) / CS)), int(round((a[1] - 185) / CS)); ex, ez = int(round((b[0] + 30) / CS)), int(round((b[1] - 185) / CS))
    openq = [(0, sx, sz)]; g = {(sx, sz): 0}; par = {}
    nb = [(1, 0, 1), (-1, 0, 1), (0, 1, 1), (0, -1, 1), (1, 1, 1.414), (1, -1, 1.414), (-1, 1, 1.414), (-1, -1, 1.414)]
    cache = {}
    def c(i, j):
        if (i, j) not in cache:
            cache[(i, j)] = cost(*cell_xz(i, j)) if 0 <= i < NX and 0 <= j < NZ else None
        return cache[(i, j)]
    while openq:
        f, i, j = heapq.heappop(openq)
        if (i, j) == (ex, ez): break
        if f - 0 > g[(i, j)] + math.hypot(ex - i, ez - j) + 1e-6 and False: continue
        for di, dj, dd in nb:
            ni, nj = i + di, j + dj; cc = c(ni, nj)
            if cc is None and (ni, nj) != (ex, ez): continue
            ng = g[(i, j)] + dd * (cc or 1)
            if ng < g.get((ni, nj), 1e18):
                g[(ni, nj)] = ng; par[(ni, nj)] = (i, j); heapq.heappush(openq, (ng + math.hypot(ex - ni, ez - nj), ni, nj))
    if (ex, ez) not in par and (sx, sz) != (ex, ez): return None
    pts = [(ex, ez)]
    while pts[-1] != (sx, sz): pts.append(par[pts[-1]])
    pts = [cell_xz(i, j) for i, j in reversed(pts)]
    return pts
def rdp(pts, eps):
    if len(pts) < 3: return pts
    a, b = pts[0], pts[-1]; dm, idx = 0, 0
    for i in range(1, len(pts) - 1):
        d = seg_d(pts[i][0], pts[i][1], a[0], a[1], b[0], b[1])
        if d > dm: dm, idx = d, i
    if dm > eps: return rdp(pts[:idx + 1], eps)[:-1] + rdp(pts[idx:], eps)
    return [a, b]
# --- spline sampling (must match builder's Catmull-Rom with 2 m steps)
def CR(p0, p1, p2, p3, t):
    t2, t3 = t * t, t * t * t
    return tuple(0.5 * ((2 * p1[i]) + (-p0[i] + p2[i]) * t + (2 * p0[i] - 5 * p1[i] + 4 * p2[i] - p3[i]) * t2 + (-p0[i] + 3 * p1[i] - 3 * p2[i] + p3[i]) * t3) for i in range(2))
def spline(p):
    o = []
    for i in range(len(p) - 1):
        p0 = p[max(0, i - 1)]; p1 = p[i]; p2 = p[i + 1]; p3 = p[min(len(p) - 1, i + 2)]
        n = max(2, math.ceil(math.hypot(p2[0] - p1[0], p2[1] - p1[1]) / 2))
        for kk in range(n): o.append(CR(p0, p1, p2, p3, kk / n))
    o.append(p[-1]); return o
def polyline_wet(pl, margin):
    # does the (Catmull-Rom smoothed, 1 m resampled) polyline come within `margin` of the real water outside bridge exemptions?
    sp = spline(pl) if len(pl) > 1 else pl
    for p, q in zip(sp[:-1], sp[1:]):
        L = math.hypot(q[0] - p[0], q[1] - p[1]); n = max(1, int(L))
        for k in range(n + 1):
            x = p[0] + (q[0] - p[0]) * k / n; z = p[1] + (q[1] - p[1]) * k / n
            if wd(x, z) < margin and not near_bridge(x, z, 6.0): return True
    return False
def chain(points, wmax=26):
    out = []
    for a, b in zip(points[:-1], points[1:]):
        r = astar(a, b, wmax)
        if r is None: return None
        full = [(a[0], a[1])] + r[1:-1] + [(b[0], b[1])]
        for eps in (3.0, 1.5, 0.0):
            cand = rdp(full, eps) if eps > 0 else full
            if not polyline_wet(cand, 1.2): break
        r = cand
        out += r if not out else r[1:]
    return out

# ------------------------------------------------------------------ the network (nodes, edges)
N = {'S': (150, 197), 'J1': (147, 226), 'J2': (145, 252), 'BH1': (151, 262.5), 'NB': (151, 319.5), 'F': (141, 342), 'GW': (141, 354), 'PB': PBOT,
     'RE': (126.5, 349), 'RS': (103, 324.5), 'RW': (79.5, 349), 'RN': (103, 373.5), 'W1': (57, 347), 'W2': (57, 338.5), 'S2': (25, 295.5),
     'AS': (34, 360), 'WN': (8, 384), 'G1': (74, 402), 'OW': (-8, 383), 'B3N': (185, 318.5), 'B3S': (185, 258.5), 'SE': (176, 240), 'RC': (122, 226),
     'EC': (176, 338), 'OV': (186, 349), 'DK': (169, 309), 'DKT': (169, 316), 'O1': (45, 286), 'O2': (40, 254), 'O3': (8, 256), 'O4': (3, 278),
     'SW1': (92, 240)}
EDGES = [  # id, kind, node list (A* between consecutive nodes unless 'M'), mode
 ('E1', 'main', ['S', 'J1'], 'A'), ('E2', 'main', ['J1', 'J2'], 'A'), ('E3', 'main', ['J2', 'BH1'], 'A'),
 ('E4', 'main', ['NB', 'F'], 'A'), ('E5', 'road', ['F', 'GW', 'PB'], 'M'),
 ('E6', 'lane', ['F', 'RE'], 'A'), ('E7', 'lane', ['NB', (128, 322), 'RS'], 'A'), ('E8', 'lane', ['RS', (80, 328), 'W2'], 'A'),
 ('E9', 'lane', ['RW', 'W1'], 'A'), ('E10', 'lane', ['W1', 'W2'], 'M'), ('E11', 'lane', ['W1', 'AS'], 'A'),
 ('E13', 'lane', ['AS', (14, 366), 'WN'], 'A'), ('E14', 'lane', ['WN', (4, 406), (12, 430), (36, 434), (62, 428), 'G1'], 'A'),
 ('E15', 'lane', ['G1', (88, 390), 'RN'], 'A'), ('E16', 'trail', ['G1', (90, 414), (106, 421), (116, 400), (110, 383), 'RN'], 'A'),
 ('E17', 'trail', ['WN', 'OW'], 'M'),
 ('E18', 'lane', ['S2', 'O1', 'O2', 'O3', 'O4', 'S2'], 'A'),
 ('E20', 'lane', ['J1', 'RC'], 'A'), ('E21', 'lane', ['J1', 'SE'], 'A'), ('E22', 'lane', ['SE', 'B3S'], 'A'),
 ('E23', 'lane', ['B3N', (170, 324), 'NB'], 'A'), ('E24', 'lane', ['F', (160, 342), 'EC'], 'A'), ('E25', 'trail', ['EC', 'OV'], 'A'),
 ('E26', 'trail', ['DKT', 'DK'], 'M'), ('E27', 'trail', ['EC', 'DKT'], 'A')]
HW = {'main': 2.6, 'road': 3.6, 'lane': 1.7, 'trail': 0.85}
def nodepos(n): return N[n] if isinstance(n, str) else n
paths = {}
for eid, kind, nodes, mode in EDGES:
    pts = [nodepos(n) for n in nodes]
    if mode == 'M': line = pts
    else:
        line = chain(pts, 33 if eid == 'E19' else (28 if kind == 'trail' else 24))
        if line is None:
            print('NO PATH', eid, nodes); continue
    paths[eid] = (kind, [(round(x, 1), round(z, 1)) for x, z in line])
samples = {eid: spline(pl) for eid, (kd, pl) in paths.items()}
allpath = [(eid, paths[eid][0], s) for eid, s in samples.items()]
def path_clear(x, z, ignore=None):
    best = 1e9
    for eid, kd, s in allpath:
        for a, b in zip(s[:-1], s[1:]):
            best = min(best, seg_d(x, z, a[0], a[1], b[0], b[1]) - HW[kd])
    return best
# path report
issues = 0
for eid, (kd, pl) in paths.items():
    bad = []
    for (x, z) in samples[eid]:
        s = slope(x, z, 2.0)
        if s > 24: bad.append(('slope%d' % s, round(x), round(z)))
        elif wd(x, z) < 1.0 and not near_bridge(x, z, 6.0): bad.append(('water%.1f' % wd(x, z), round(x), round(z)))
    if bad: issues += 1; print(eid, kd, 'issues', len(bad), bad[:3])
print('edges', len(paths), 'edges with issues', issues)

# ------------------------------------------------------------------ footprints and validation
def corners(cx, cz, w, d, yaw):
    th = math.radians(yaw); c, s = math.cos(th), math.sin(th)
    return [(cx + lx * c + lz * s, cz - lx * s + lz * c) for lx, lz in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2))]
def sat(a, b):
    for poly in (a, b):
        for i in range(4):
            p1, p2 = poly[i], poly[(i + 1) % 4]; nx, nz = -(p2[1] - p1[1]), p2[0] - p1[0]
            pa = [x * nx + z * nz for x, z in a]; pb = [x * nx + z * nz for x, z in b]
            if max(pa) < min(pb) or max(pb) < min(pa): return False
    return True
def pt_rect_dist(px, pz, cx, cz, w, d, yaw):
    th = math.radians(yaw); c, s = math.cos(th), math.sin(th)
    lx = (px - cx) * c - (pz - cz) * s; lz = (px - cx) * s + (pz - cz) * c
    dx = max(abs(lx) - w / 2, 0); dz = max(abs(lz) - d / 2, 0); return math.hypot(dx, dz)
def rect_path_dist(cx, cz, w, d, yaw):
    best = 1e9
    for eid, kd, s in allpath:
        for (x, z) in s[::1]:
            dd = pt_rect_dist(x, z, cx, cz, w, d, yaw) - HW[kd]
            if dd < best: best = dd
            if best < -5: return best
    return best
def seg_rect_hit(a, b, cx, cz, w, d, yaw, margin):
    return any(pt_rect_dist(a[0] + (b[0] - a[0]) * t / 8, a[1] + (b[1] - a[1]) * t / 8, cx, cz, w, d, yaw) < margin for t in range(9))
SIZES = {'cottage': (6.0, 7.4), 'treehouse': (8.0, 8.0), 'stall': (4.2, 2.6), 'workshop': (7.2, 8.0), 'hut': (4.2, 5.0), 'storehouse': (5.6, 6.8), 'ruin': (7.0, 7.0), 'shrine': (3.4, 3.4), 'statue': (1.8, 1.8)}
SETTLE = {'cottage', 'treehouse', 'stall', 'workshop', 'hut', 'storehouse'}
placed = []     # dicts: kind,x,z,yaw,w,d
def rect_of(kd, x, z, yaw, jw=1.0, jd=1.0):
    w, d = SIZES[kd]; return (x, z, w * jw, d * jd, yaw)
def valid(kd, x, z, yaw, w, d, clear=1.7, door_len=3.0, allow_path=0.0, in_ring=False):
    y = gh(x, z)
    if y is None: return False
    lim = 13 if kd in SETTLE else 24
    if slope(x, z, max(w, d) / 2) > lim: return False
    # rotated rect corner heights: avoid steep sites
    cs = corners(x, z, w, d, yaw)
    ys = [gh(*c) for c in cs]
    if any(v is None for v in ys) or max(ys) - min(ys) > (2.2 if kd in SETTLE else 3.2): return False
    wm = 5.0 if kd in SETTLE else 3.0
    pts_ = cs + [(x, z)] + [((cs[i][0] + cs[(i + 1) % 4][0]) / 2, (cs[i][1] + cs[(i + 1) % 4][1]) / 2) for i in range(4)]
    for c in pts_:
        if wd(*c) < wm: return False
    # door strip and a ring around the footprint
    th0 = math.radians(yaw); fx0, fz0 = -math.sin(th0), -math.cos(th0)
    for ds in (d / 2 + 1.5, d / 2 + 3.0):
        if wd(x + fx0 * ds, z + fz0 * ds) < 1.5: return False
    me = corners(x, z, w + 2 * clear, d + 2 * clear, yaw)
    # temples / big structures
    if not (kd in ('shrine', 'statue', 'ruin') and allow_path < 0):
        pass
    if abs(x - A_C[0]) < A_R[0] + w / 2 and abs(z - A_C[1]) < A_R[1] + d / 2 and kd != 'statue' and kd != 'shrine' and kd != 'ruin': return False
    if abs(x - A_C[0]) < A_R[0] - 4 and abs(z - A_C[1]) < A_R[1] - 4: return False
    if in_B(x, z, max(w, d) / 2 - (4 if kd in ('shrine', 'statue', 'ruin') else 0)): return False
    if math.hypot(x - TOWER[0], z - TOWER[1]) < 17 + max(w, d) / 2 and kd in SETTLE: return False
    if math.hypot(x - TOWER[0], z - TOWER[1]) < 15 + max(w, d) / 2: return False
    if not in_ring and math.hypot(x - RING[0], z - RING[1]) < RING_R + 2 + max(w, d) / 2: return False
    # portal group corridor
    if seg_d(x, z, PBOT[0], PBOT[1], PORTAL[0], PORTAL[1]) < 9 + max(w, d) / 2: return False
    if math.hypot(x - STAIR_FOOT[0], z - STAIR_FOOT[1]) < 8 + max(w, d) / 2: return False
    # forecourt and pavilions
    if FOREC[0] - 2 - w / 2 < x < FOREC[2] + 2 + w / 2 and FOREC[1] - 2 - d / 2 < z < FOREC[3] + 2 + d / 2: return False
    for n, (px, pz, py) in PAV.items():
        if math.hypot(x - px, z - pz) < 7.5 + max(w, d) / 2: return False
    if math.hypot(x - 114, z - 409) < 6 + max(w, d) / 2: return False      # sacred tree trunk
    if 174 < x < 190 and 344 < z < 366: return False                         # east terrace
    if math.hypot(x - 190, z - 353) < 6: return False
    if math.hypot(x - 169, z - 302) < 7: return False                        # dock
    for b, (p0, p1, kind) in BRIDGES.items():
        if seg_d(x, z, p0[0], p0[1], p1[0], p1[1]) < 8 + max(w, d) / 2: return False
    # paths: footprint must clear every path, door strip is allowed to touch a lane
    if kd != 'statue' and rect_path_dist(x, z, w, d, yaw) < allow_path + 0.9: return False
    # other buildings
    for o in placed:
        a = corners(o['x'], o['z'], o['w'] + 2.4, o['d'] + 2.4, o['yaw'])
        if sat(me, a): return False
    # door strip free of other buildings
    th = math.radians(yaw); fx, fz = -math.sin(th), -math.cos(th)
    dx, dz = x + fx * (d / 2 + door_len / 2), z + fz * (d / 2 + door_len / 2)
    strip = corners(dx, dz, min(w, 3.0), door_len, yaw)
    for o in placed:
        if sat(strip, corners(o['x'], o['z'], o['w'], o['d'], o['yaw'])): return False
    return True
def face(x, z, tx, tz): return math.degrees(math.atan2(-(tx - x), -(tz - z)))
def try_place(kd, x, z, tx, tz, tries=1, jw=None, jd=None, **kw):
    w0, d0 = SIZES[kd]
    for t in range(tries):
        w = w0 * (jw or random.uniform(0.85, 1.2)); d = d0 * (jd or random.uniform(0.85, 1.2))
        yaw = face(x, z, tx, tz) + random.uniform(-5, 5)
        if valid(kd, x, z, yaw, w, d, **kw):
            placed.append({'kind': kd, 'x': round(x, 1), 'z': round(z, 1), 'yaw': round(yaw, 1), 'w': round(w, 1), 'd': round(d, 1)}); return True
    return False
def along(eid, kinds, side, start=6, end=None, gap=(2.5, 7), setback=(1.0, 3.0), prob=0.82):
    kd0, pl = paths[eid]; s = samples[eid]
    # arclength parametrisation
    acc = [0]
    for a, b in zip(s[:-1], s[1:]): acc.append(acc[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    L = acc[-1]; pos = max(start, 30) if eid == 'E1' else start; n = 0; ki = 0
    while pos < (end or L - 4):
        i = max(1, next((j for j, v in enumerate(acc) if v >= pos), len(acc) - 1))
        a, b = s[i - 1], s[i]; tx, tz = b[0] - a[0], b[1] - a[1]; ln = math.hypot(tx, tz) or 1; tx, tz = tx / ln, tz / ln
        nx, nz = -tz * side, tx * side
        kd = kinds[ki % len(kinds)]; ki += 1; w, d = SIZES[kd]
        ok = False
        if random.random() < prob:
            for off in (0, 1.2, -0.6, 2.4):
                dist = HW[kd0] + max(w, d) / 2 + random.uniform(*setback) + off
                cx, cz = b[0] + nx * dist, b[1] + nz * dist
                if try_place(kd, cx, cz, b[0], b[1], tries=2): ok = True; n += 1; break
        pos += (max(w, d) + random.uniform(*gap)) if ok else 3.5
    return n
def court(cx, cz, r, kinds, n, start=0, jitter=8):
    c = 0
    for i in range(n):
        a = math.radians(start + i * 360 / n + random.uniform(-jitter, jitter)); kd = kinds[i % len(kinds)]
        done = False
        for t in range(14):
            rr = r + random.uniform(-1, 7); aa = a + math.radians(random.uniform(-35, 35))
            x, z = cx + rr * math.sin(aa), cz + rr * math.cos(aa)
            if try_place(kd, x, z, cx, cz, tries=2): c += 1; break
    return c
def add_fixed(kd, x, z, yaw, w=None, d=None):
    w = w or SIZES[kd][0]; d = d or SIZES[kd][1]
    if valid(kd, x, z, yaw, w, d, clear=1.0, allow_path=-0.5):
        placed.append({'kind': kd, 'x': x, 'z': z, 'yaw': yaw, 'w': w, 'd': d}); return True
    return False
cnt = {}
# market ring stalls: inside the ring, ring of 6, facing the fountain, strictly within the plaza circle
for i in range(6):
    a = math.radians(30 + i * 60); x, z = RING[0] + 11.5 * math.sin(a), RING[1] + 11.5 * math.cos(a)
    yaw = face(x, z, RING[0], RING[1])
    placed.append({'kind': 'stall', 'x': round(x, 1), 'z': round(z, 1), 'yaw': round(yaw, 1), 'w': 4.0, 'd': 2.6})
# settlement clusters
cnt['rootstead'] = court(122, 224, 11, ['cottage', 'cottage', 'treehouse', 'hut', 'cottage'], 5, 20)
cnt['westbank'] = court(38, 350, 13, ['cottage', 'treehouse', 'cottage', 'workshop', 'cottage', 'hut'], 6, 10)
cnt['reedbank'] = court(176, 332, 10, ['cottage', 'workshop', 'cottage', 'storehouse'], 4, 200)
cnt['hearths'] = 0
for eid, kinds, side in [('E1', ['cottage', 'hut', 'storehouse', 'cottage'], 1), ('E1', ['cottage', 'cottage', 'hut'], -1), ('E2', ['workshop', 'cottage', 'stall', 'cottage'], 1), ('E2', ['cottage', 'storehouse', 'stall'], -1),
                         ('E4', ['hut', 'storehouse', 'hut'], 1), ('E21', ['cottage', 'cottage', 'hut', 'workshop'], 1), ('E21', ['cottage', 'storehouse'], -1), ('E20', ['cottage', 'hut', 'cottage'], 1),
                         ('E9', ['cottage', 'stall', 'cottage'], 1), ('E9', ['cottage', 'workshop'], -1), ('E7', ['hut', 'cottage'], 1), ('E8', ['cottage', 'treehouse', 'cottage', 'hut'], 1), ('E8', ['cottage', 'storehouse'], -1),
                         ('E11', ['cottage', 'cottage'], 1), ('E11', ['treehouse', 'cottage', 'hut'], -1), ('E23', ['hut', 'hut', 'cottage'], -1), ('E24', ['cottage', 'workshop'], -1),
                         ('E18', ['hut', 'cottage'], -1)]:
    cnt['hearths'] += along(eid, kinds, side)
# deliberate tree houses at the edges of forest clearings (anticipating big trees)
for (x, z, tx, tz) in [(105, 236, 120, 245), (72, 398, 80, 392), (188, 330, 176, 332), (14, 346, 26, 352), (196, 232, 178, 242), (132, 206, 146, 214)]:
    try_place('treehouse', x, z, tx, tz, tries=3)
# ruins, shrines, statues: placed by intent
ruin_spots = [  # Remembered Gardens around A (outside the keep-out) + orchard + grove + west + B precinct
 ('ruin', 66, 392), ('ruin', 70, 418), ('ruin', 8, 412), ('ruin', 12, 436), ('ruin', 55, 438), ('shrine', 62, 408), ('shrine', 4, 394), ('statue', 52, 366), ('statue', 20, 372),
 ('ruin', 14, 289), ('ruin', 46, 266), ('ruin', 60, 288), ('shrine', 10, 270), ('statue', 28, 252), ('ruin', 0, 262),
 ('ruin', 84, 410), ('shrine', 98, 402), ('ruin', 106, 425), ('statue', 96, 392), ('ruin', 120, 428), ('shrine', 128, 392),
 ('ruin', -14, 372), ('ruin', -6, 408), ('ruin', 4, 445), ('shrine', -4, 360), ('ruin', 38, 446),
 ('shrine', 116, 366), ('statue', 124, 372), ('ruin', 108, 376), ('statue', 152, 321), ('statue', 148, 290), ('ruin', 196, 340), ('ruin', 210, 310), ('shrine', 200, 372),
 ('ruin', 118, 252), ('statue', 160, 232), ('ruin', 100, 215), ('ruin', 195, 205)]
for kd, x, z in ruin_spots:
    random.random()
    got = False
    for r in [0, 3, 5, 7, 9, 11, 14]:
        for a in range(0, 360, 30):
            xx, zz = x + r * math.cos(math.radians(a)), z + r * math.sin(math.radians(a)); yw = random.uniform(0, 360)
            w, d = SIZES[kd]
            ok = valid(kd, xx, zz, yw, w, d, clear=1.2, allow_path=0.6, door_len=0.5) if kd != 'statue' else valid(kd, xx, zz, 0, 1.8, 1.8, clear=1.0, allow_path=0.6, door_len=0.5)
            if ok: placed.append({'kind': kd, 'x': round(xx, 1), 'z': round(zz, 1), 'yaw': round(yw, 1), 'w': w, 'd': d}); got = True; break
        if got: break
inh = [p for p in placed if p['kind'] in SETTLE]; rui = [p for p in placed if p['kind'] not in SETTLE]
print('placed', len(placed), 'inhabited', len(inh), 'ruins/shrines/statues', len(rui), cnt)
# final cross-check: every pair of rects, every rect vs path/ring/temple
bad = 0
for i, a in enumerate(placed):
    ca = corners(a['x'], a['z'], a['w'], a['d'], a['yaw'])
    for b in placed[i + 1:]:
        if sat(ca, corners(b['x'], b['z'], b['w'], b['d'], b['yaw'])) and not (a['kind'] == 'stall' and b['kind'] == 'stall'): bad += 1
print('building/building overlaps', bad)

# ------------------------------------------------------------------ junctions
def endpoints():
    ends = {}
    for eid, (kd, pl) in paths.items():
        for p in (pl[0], pl[-1]): ends.setdefault((round(p[0]), round(p[1])), []).append(kd)
    return ends
junc = []
for (x, z), kds in endpoints().items():
    if len(kds) >= 2: junc.append((x, z, max(HW[k] for k in kds) + 0.6, kds))
# ------------------------------------------------------------------ write C# data
def poly(P): return ';'.join('%g,%g' % (p[0], p[1]) for p in P)
data = json.loads(re.search(r'```json\n(.*?)```', open(SP + 'plan2_out.txt', encoding='utf-8').read(), re.S).group(1))
REG = list(data['regions']) + [
 {'id': 'R17', 'type': 'rock-slope', 'name': 'Southern Cliff Feet', 'polygon': [[60, 190], [120, 190], [100, 230], [60, 240]]},
 {'id': 'R18', 'type': 'rock-slope', 'name': 'South-East Cliff Feet', 'polygon': [[180, 190], [240, 190], [235, 238], [207, 237], [190, 220]]},
 {'id': 'R12b', 'type': 'jungle-dense', 'name': 'Reedbank Jungle', 'polygon': [[188, 322], [196, 322], [196, 345], [188, 345]]},
 {'id': 'R11b', 'type': 'jungle-dense', 'name': 'Grove Jungle', 'polygon': [[65, 410], [92, 412], [92, 432], [65, 432]]}]
L = ['// GENERATED by scratchpad layout.py from the approved Reclaimed Kingdom plan (Phase A.5). Do not edit by hand.', 'public static class ValleyData {',
     '  public const float BScale = %gf; public const float BX = %gf; public const float BZ = %gf;' % (BSCALE / 1.0, BC[0], BC[1]),
     '  public const float PortalX = %.2ff; public const float PortalZ = %.2ff; public const float PortalYaw = 30.7f;' % (PORTAL[0], PORTAL[1]),
     '  public static readonly string[] Regions = {']
for R in REG: L.append('    "%s|%s|%s|%s",' % (R['id'], R['type'], R['name'], poly(R['polygon'])))
L += ['  };', '  public static readonly string[] Paths = {']
for eid, (kd, pl) in paths.items(): L.append('    "%s|%s|%s",' % (eid, kd, poly(pl)))
L += ['  };', '  public static readonly string[] Junctions = {']
for (x, z, r, kds) in junc: L.append('    "%g,%g,%.1f",' % (x, z, r))
L += ['  };', '  public static readonly string[] Bridges = {']
for b, (p0, p1, kind) in BRIDGES.items(): L.append('    "%s|%s|%s",' % (b, kind, poly([p0, p1])))
L += ['  };', '  public static readonly string[] Buildings = {']
for p in placed: L.append('    "%s,%g,%g,%g,%g,%g",' % (p['kind'], p['x'], p['z'], p['yaw'], p['w'], p['d']))
L += ['  };', '  public static readonly string[] Pois = {']
for p in data['pois']:
    if p['id'] in ('D2', 'T1', 'T2'): continue
    L.append('    "%s|%s|%g,%g|%s",' % (p['id'], p['kind'], p['x'], p['z'], p['name']))
L += ['  };', '}']
open(OUT, 'w', encoding='utf-8').write('\n'.join(L) + '\n')
json.dump({'paths': {k: v for k, v in paths.items()}, 'placed': placed, 'junc': junc, 'portal': PORTAL, 'pbot': PBOT, 'bc': BC}, open(SP + 'layout_out.json', 'w'))
# ------------------------------------------------------------------ debug overlay
im = Image.open(HS + 'plan_valley.jpg').convert('RGBA'); ov = Image.new('RGBA', im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
def P(x, z): return (725 + (x - 108) * 3.1, 395 - (z - 353) * 3.1)
col = {'main': (255, 230, 60, 255), 'road': (255, 255, 255, 255), 'lane': (255, 160, 60, 255), 'trail': (255, 100, 220, 255)}
for eid, s in samples.items():
    kd = paths[eid][0]; d.line([P(*p) for p in s], fill=col[kd], width=int(HW[kd] * 2 * 3.1) + 1, joint='curve')
for x, z, r, k in junc: q = P(x, z); d.ellipse([q[0] - r * 3.1, q[1] - r * 3.1, q[0] + r * 3.1, q[1] + r * 3.1], fill=(255, 255, 255, 200))
for p in placed:
    cs = corners(p['x'], p['z'], p['w'], p['d'], p['yaw']); c = (40, 120, 255, 230) if p['kind'] in SETTLE else (190, 90, 255, 230)
    d.polygon([P(*q) for q in cs], fill=c, outline=(0, 0, 0, 255))
for b, (p0, p1, kind) in BRIDGES.items(): d.line([P(*p0), P(*p1)], fill=(130, 80, 40, 255), width=10)
q = P(*RING); r = RING_R * 3.1; d.ellipse([q[0] - r, q[1] - r, q[0] + r, q[1] + r], outline=(255, 255, 255, 255), width=3)
Image.alpha_composite(im, ov).convert('RGB').crop((0, 0, 1270, 965)).save(HS + 'layout_debug.jpg', quality=85)
print('portal', PORTAL, 'pbot', PBOT, 'stairfoot', STAIR_FOOT, 'junctions', len(junc))
