"""Вырезает из модели терминала (ingenico_ict220.glb) огрызок витого шнура, запечённый генератором, и закрывает отверстие. Кабель строит AdmV5Builder целиком.
Запуск один раз: python3 tools/models/cut_terminal_cord.py"""
import json, os, struct
import numpy as np

P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/ADM/Models/ingenico_ict220.glb")
b = open(P, "rb").read(); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + n]); B = b[28 + n:]


def view(i):
    v = j["bufferViews"][i]; o = v.get("byteOffset", 0); return B[o:o + v["byteLength"]]


pr = j["meshes"][0]["primitives"][0]; A = j["accessors"]
get = lambda i, t, c: np.frombuffer(view(A[i]["bufferView"]), t, A[i]["count"] * c, A[i].get("byteOffset", 0)).reshape(-1, c)
V = get(pr["attributes"]["POSITION"], "<f4", 3); N = get(pr["attributes"]["NORMAL"], "<f4", 3); U = get(pr["attributes"]["TEXCOORD_0"], "<f4", 2); T = np.frombuffer(view(A[pr["indices"]]["bufferView"]), "<u2", A[pr["indices"]]["count"]).reshape(-1, 3).astype(int)
if V[:, 0].max() < .1: raise SystemExit("шнур уже вырезан")
cord = (V[:, 0] > .06) | (V[:, 2] < -.4345)          # тело терминала кончается на x = 0,042 и z = −0,434
T = T[~cord[T].any(1)]
w = np.unique(np.round(V, 5), axis=0, return_inverse=True)[1].ravel(); rep = {}
for i, k in enumerate(w): rep.setdefault(k, i)
E = {}
for t in T:
    for a, c in ((0, 1), (1, 2), (2, 0)): E[(w[t[a]], w[t[c]])] = 1
nx = {a: c for a, c in E if (c, a) not in E}         # незамкнутые рёбра — края выреза
V, N, U, T = list(V), list(N), list(U), [list(t) for t in T]; loops = 0
while nx:
    s = next(iter(nx)); L = [s]
    while nx.get(L[-1]) not in (None, s): L.append(nx.pop(L[-1]))
    nx.pop(L[-1], None)
    if len(L) < 3: continue
    q = np.array([V[rep[k]] for k in L]); m = len(V); loops += 1; print("край", len(L), q.mean(0).round(3), np.ptp(q, axis=0).round(3))
    uv = np.mean([U[rep[k]] for k in L[:1]], axis=0); nn = np.array([0, 0, -1.], "f4")
    for p in list(q) + [q.mean(0)]: V.append(p.astype("f4")); N.append(nn); U.append(uv)
    for k in range(len(L)): T.append([m + (k + 1) % len(L), m + k, m + len(L)])
V = np.array(V, "f4"); N = np.array(N, "f4"); U = np.array(U, "f4"); T = np.array(T)
use = np.unique(T); re_ = -np.ones(len(V), int); re_[use] = np.arange(len(use)); V, N, U, T = V[use], N[use], U[use], re_[T]
print("осталось вершин", len(V), "треугольников", len(T), "габарит", V.min(0).round(3), V.max(0).round(3))
data = {A[pr["attributes"]["POSITION"]]["bufferView"]: V.tobytes(), A[pr["attributes"]["NORMAL"]]["bufferView"]: N.tobytes(), A[pr["attributes"]["TEXCOORD_0"]]["bufferView"]: U.tobytes(), A[pr["indices"]]["bufferView"]: T.astype("<u2").tobytes()}
out = b""
for i, v in enumerate(j["bufferViews"]):
    d = data.get(i, view(i)); out += b"\0" * (-len(out) % 4); v["byteOffset"] = len(out); v["byteLength"] = len(d); out += d
for k in ("POSITION", "NORMAL", "TEXCOORD_0"): A[pr["attributes"][k]]["count"] = len(V)
A[pr["indices"]]["count"] = T.size; a = A[pr["attributes"]["POSITION"]]; a["min"] = V.min(0).astype(float).tolist(); a["max"] = V.max(0).astype(float).tolist()
out += b"\0" * (-len(out) % 4); j["buffers"][0]["byteLength"] = len(out); js = json.dumps(j, separators=(",", ":")).encode(); js += b" " * (-len(js) % 4)
open(P, "wb").write(struct.pack("<4sII", b"glTF", 2, 28 + len(js) + len(out)) + struct.pack("<I4s", len(js), b"JSON") + js + struct.pack("<I4s", len(out), b"BIN\0") + out)
