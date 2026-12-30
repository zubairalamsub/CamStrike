"""
Changes the picture size of the YOLOv8 person model without retraining or extra packages.

    python Tools/resize_model.py 512 288        (width height, multiples of 32)

Reads Tools/yolo-640.onnx (the original) and writes Assets/Resources/Models/yolo.onnx.
A YOLOv8 export has its size baked into the input/output shapes, two reshapes, the anchor points and the strides.
"""
import os, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "yolo-640.onnx")
DST = os.path.join(HERE, "..", "Assets", "Resources", "Models", "yolo.onnx")


def read(b, i):
    r = s = 0
    while True:
        c = b[i]; i += 1
        r |= (c & 127) << s; s += 7
        if c < 128: return r, i


def fields(b):
    i, out = 0, []
    while i < len(b):
        k, i = read(b, i)
        w = k & 7
        if w == 0: v, i = read(b, i)
        elif w == 2:
            n, i = read(b, i); v = b[i:i + n]; i += n
        else:
            n = 4 if w == 5 else 8; v = b[i:i + n]; i += n
        out.append([k >> 3, w, v])
    return out


def num(v):
    out = bytearray()
    while True:
        out.append((v & 127) | (128 if v > 127 else 0)); v >>= 7
        if not v: return bytes(out)


def pack(fs):
    out = bytearray()
    for f, w, v in fs:
        out += num(f << 3 | w)
        out += num(v) if w == 0 else (num(len(v)) + v if w == 2 else v)
    return bytes(out)


def anchors(w, h):
    xs, ys, st = [], [], []
    for s in (8, 16, 32):
        for y in range(h // s):
            for x in range(w // s): xs.append(x + .5); ys.append(y + .5); st.append(float(s))
    n = len(xs)
    return n, struct.pack(f"<{2 * n}f", *xs, *ys), struct.pack(f"<{n}f", *st)


def half_or_float(data, dtype):
    """dtype 1 = float32, 10 = float16"""
    if dtype == 1: return data
    n = len(data) // 4
    return struct.pack(f"<{n}e", *struct.unpack(f"<{n}f", data))


def resize(b, w, h):
    n0 = 8400
    n, pts, strides = anchors(w, h)
    old_n, old_pts, old_strides = anchors(640, 640)
    assert old_n == n0
    changed = dict(points=0, strides=0, reshapes=0, dims=0)

    def tensor(t):
        fs = fields(t)
        dt = next(v for f, _, v in fs if f == 2)
        for x in fs:
            if x[0] == 1 and x[1] == 0 and x[2] == n0: x[2] = n
            elif x[0] == 9 and dt == 7 and struct.pack("<q", n0) in x[2]:
                x[2] = x[2].replace(struct.pack("<q", n0), struct.pack("<q", n)); changed["reshapes"] += 1
            elif x[0] == 9 and x[2] == half_or_float(old_pts, dt): x[2] = half_or_float(pts, dt); changed["points"] += 1
            elif x[0] == 9 and x[2] == half_or_float(old_strides, dt): x[2] = half_or_float(strides, dt); changed["strides"] += 1
        return pack(fs)

    def value_info(v, new):
        """ValueInfo.type(2).tensor_type(1).shape(2).dim(1).dim_value(1)"""
        vi = fields(v)
        for a in vi:
            if a[0] != 2: continue
            ty = fields(a[2])
            for t in ty:
                tt = fields(t[2])
                for s in tt:
                    if s[0] != 2: continue
                    dims = fields(s[2])
                    assert len(dims) == len(new)
                    for d, size in zip(dims, new): d[2] = pack([[1, 0, size]])
                    s[2] = pack(dims); changed["dims"] += 1
                t[2] = pack(tt)
            a[2] = pack(ty)
        return pack(vi)

    model = fields(b)
    for m in model:
        if m[0] != 7: continue
        graph = fields(m[2])
        for g in graph:
            if g[0] == 1:
                node = fields(g[2])
                for a in node:
                    if a[0] != 5: continue
                    attr = fields(a[2])
                    for t in attr:
                        if t[0] == 5: t[2] = tensor(t[2])
                    a[2] = pack(attr)
                g[2] = pack(node)
            elif g[0] == 11: g[2] = value_info(g[2], (1, 3, h, w))
            elif g[0] == 12: g[2] = value_info(g[2], (1, 84, n))
        m[2] = pack(graph)
    assert changed == dict(points=2, strides=1, reshapes=2, dims=2), changed
    return pack(model), n


if __name__ == "__main__":
    w, h = int(sys.argv[1]), int(sys.argv[2])
    assert w % 32 == 0 and h % 32 == 0
    src = open(SRC, "rb").read()
    same, _ = resize(src, 640, 640)
    assert same == src, "this model is laid out differently from what this tool expects"
    out, n = resize(src, w, h)
    open(DST, "wb").write(out)
    print(f"{w} x {h}, {n} anchors, {len(out)} bytes")
