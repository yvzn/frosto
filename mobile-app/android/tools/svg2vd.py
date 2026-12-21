"""Minimal SVG -> Android VectorDrawable converter for the website's unDraw illustrations.

Supports: path, circle, ellipse, rect (rx/ry), polygon, polyline, g, symbol/use,
translate/rotate/scale transforms (as nested groups), fill/stroke inheritance,
opacity, fill-opacity, stroke-opacity, simple horizontal dashed lines.

Usage, from the repository root:
  python mobile-app/android/tools/svg2vd.py site-11ty/src/assets/asset/<name>.svg \
      mobile-app/android/app/src/main/res/drawable[-night]/illustration_<name>.xml [--night]
"""
import re
import sys
import xml.etree.ElementTree as ET

SVG = "{http://www.w3.org/2000/svg}"
XLINK = "{http://www.w3.org/1999/xlink}"

# Dark theme: the dark ink of unDraw disappears on #212529, light greys glow.
NIGHT = {
    "#3f3d56": "#9a98b0",
    "#2f2e41": "#77768c",
    "#090814": "#77768c",
    "#e6e6e6": "#495057",
    "#f2f2f2": "#3a4047",
    "#dcdce2": "#5a6169",
    "#c4c4cc": "#6c757d",
    "#eef3fb": "#d5e3f8",
    "#cacaca": "#5a6169",
    "#ccc": "#5a6169",
}

INHERITED = ["fill", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin",
             "fill-opacity", "stroke-opacity", "fill-rule", "stroke-dasharray"]


def num(s):
    return float(s) if s not in (None, "") else 0.0


def fmt(x):
    s = f"{x:.3f}".rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def norm_color(c, night):
    if c is None:
        return None
    c = c.strip().lower()
    if c == "none":
        return "NONE"
    if c in ("white",):
        c = "#fff"
    if c in ("black",):
        c = "#000"
    if night and c in NIGHT:
        c = NIGHT[c]
    if re.fullmatch(r"#[0-9a-f]{3}", c):
        c = "#" + "".join(ch * 2 for ch in c[1:])
    return c.upper()


def parse_style(el):
    attrs = dict(el.attrib)
    style = attrs.pop("style", None)
    if style:
        for part in style.split(";"):
            if ":" in part:
                k, v = part.split(":", 1)
                attrs[k.strip()] = v.strip()
    return attrs


def parse_transforms(t):
    out = []
    for name, args in re.findall(r"(\w+)\s*\(([^)]*)\)", t or ""):
        a = [float(x) for x in re.split(r"[\s,]+", args.strip()) if x]
        out.append((name, a))
    return out


def group_open(name, a):
    if name == "translate":
        return f'<group android:translateX="{fmt(a[0])}" android:translateY="{fmt(a[1] if len(a) > 1 else 0)}">'
    if name == "rotate":
        if len(a) == 3:
            return f'<group android:rotation="{fmt(a[0])}" android:pivotX="{fmt(a[1])}" android:pivotY="{fmt(a[2])}">'
        return f'<group android:rotation="{fmt(a[0])}">'
    if name == "scale":
        sy = a[1] if len(a) > 1 else a[0]
        return f'<group android:scaleX="{fmt(a[0])}" android:scaleY="{fmt(sy)}">'
    raise ValueError(f"unsupported transform {name}")


def rect_path(x, y, w, h, rx, ry):
    if rx == 0 and ry == 0:
        return f"M{fmt(x)},{fmt(y)}h{fmt(w)}v{fmt(h)}h{fmt(-w)}z"
    rx = min(rx or ry, w / 2)
    ry = min(ry or rx, h / 2)
    return (f"M{fmt(x + rx)},{fmt(y)}h{fmt(w - 2 * rx)}"
            f"a{fmt(rx)},{fmt(ry)} 0,0 1,{fmt(rx)},{fmt(ry)}v{fmt(h - 2 * ry)}"
            f"a{fmt(rx)},{fmt(ry)} 0,0 1,{fmt(-rx)},{fmt(ry)}h{fmt(-(w - 2 * rx))}"
            f"a{fmt(rx)},{fmt(ry)} 0,0 1,{fmt(-rx)},{fmt(-ry)}v{fmt(-(h - 2 * ry))}"
            f"a{fmt(rx)},{fmt(ry)} 0,0 1,{fmt(rx)},{fmt(-ry)}z")


def ellipse_path(cx, cy, rx, ry):
    return (f"M{fmt(cx - rx)},{fmt(cy)}a{fmt(rx)},{fmt(ry)} 0,1 0,{fmt(2 * rx)},0"
            f"a{fmt(rx)},{fmt(ry)} 0,1 0,{fmt(-2 * rx)},0z")


def dashed(d, dash):
    m = re.fullmatch(r"M\s*([-\d.]+)[\s,]+([-\d.]+)\s*h\s*([-\d.]+)", d.strip())
    if not m:
        return d
    x, y, length = map(float, m.groups())
    on, off = [float(v) for v in re.split(r"[\s,]+", dash.strip())][:2]
    parts, pos = [], 0.0
    while pos < length:
        seg = min(on, length - pos)
        parts.append(f"M{fmt(x + pos)},{fmt(y)}h{fmt(seg)}")
        pos += on + off
    return "".join(parts)


class Converter:
    def __init__(self, root, night):
        self.night = night
        self.symbols = {}
        for sym in root.iter(SVG + "symbol"):
            self.symbols[sym.get("id")] = sym
        self.out = []

    def emit(self, s, depth):
        self.out.append("    " * depth + s)

    def walk(self, el, inherited, depth, alpha):
        tag = el.tag.replace(SVG, "")
        if tag in ("defs", "symbol", "title", "desc", "metadata"):
            return
        attrs = parse_style(el)
        ctx = dict(inherited)
        for k in INHERITED:
            if k in attrs:
                ctx[k] = attrs[k]
        alpha = alpha * float(attrs.get("opacity", 1))

        transforms = parse_transforms(attrs.get("transform"))
        if tag == "use":
            ref = (attrs.get("href") or attrs.get(XLINK + "href") or "").lstrip("#")
            sym = self.symbols[ref]
            vb = [float(v) for v in sym.get("viewBox").split()]
            x, y = num(attrs.get("x")), num(attrs.get("y"))
            w, h = float(attrs.get("width", vb[2])), float(attrs.get("height", vb[3]))
            s = min(w / vb[2], h / vb[3])
            ox = x + (w - vb[2] * s) / 2 - vb[0] * s
            oy = y + (h - vb[3] * s) / 2 - vb[1] * s
            transforms = transforms + [("translate", [ox, oy]), ("scale", [s, s])]
        for name, a in transforms:
            self.emit(group_open(name, a), depth)
            depth += 1

        if tag in ("svg", "g", "a"):
            for child in el:
                self.walk(child, ctx, depth, alpha)
        elif tag == "use":
            for child in self.symbols[(attrs.get("href") or attrs.get(XLINK + "href")).lstrip("#")]:
                self.walk(child, ctx, depth, alpha)
        else:
            d = self.shape_path(tag, attrs)
            if d:
                self.emit_path(d, ctx, depth, alpha)

        for _ in transforms:
            depth -= 1
            self.emit("</group>", depth)

    def shape_path(self, tag, a):
        if tag == "path":
            return a.get("d")
        if tag == "circle":
            r = num(a.get("r"))
            return ellipse_path(num(a.get("cx")), num(a.get("cy")), r, r)
        if tag == "ellipse":
            return ellipse_path(num(a.get("cx")), num(a.get("cy")), num(a.get("rx")), num(a.get("ry")))
        if tag == "rect":
            rx, ry = a.get("rx"), a.get("ry")
            rxv = num(rx) if rx else (num(ry) if ry else 0)
            ryv = num(ry) if ry else rxv
            return rect_path(num(a.get("x")), num(a.get("y")), num(a.get("width")), num(a.get("height")), rxv, ryv)
        if tag in ("polygon", "polyline"):
            pts = a.get("points").strip()
            return "M" + pts + ("z" if tag == "polygon" else "")
        if tag == "line":
            return f"M{a.get('x1')},{a.get('y1')}L{a.get('x2')},{a.get('y2')}"
        raise ValueError(f"unsupported element {tag}")

    def emit_path(self, d, ctx, depth, alpha):
        fill = norm_color(ctx.get("fill", "#000"), self.night)
        stroke = norm_color(ctx.get("stroke"), self.night)
        if ctx.get("stroke-dasharray") and stroke and stroke != "NONE":
            d = dashed(d, ctx["stroke-dasharray"])
        parts = [f'<path android:pathData="{d}"']
        if fill and fill != "NONE":
            parts.append(f'android:fillColor="{fill}"')
            fa = alpha * float(ctx.get("fill-opacity", 1))
            if fa < 1:
                parts.append(f'android:fillAlpha="{fmt(fa)}"')
            if ctx.get("fill-rule") == "evenodd":
                parts.append('android:fillType="evenOdd"')
        if stroke and stroke != "NONE":
            parts.append(f'android:strokeColor="{stroke}"')
            parts.append(f'android:strokeWidth="{fmt(float(ctx.get("stroke-width", 1)))}"')
            sa = alpha * float(ctx.get("stroke-opacity", 1))
            if sa < 1:
                parts.append(f'android:strokeAlpha="{fmt(sa)}"')
            if "stroke-linecap" in ctx:
                parts.append(f'android:strokeLineCap="{ctx["stroke-linecap"]}"')
            if "stroke-linejoin" in ctx:
                parts.append(f'android:strokeLineJoin="{ctx["stroke-linejoin"]}"')
        self.emit(" ".join(parts) + " />", depth)


def main():
    src, dst = sys.argv[1], sys.argv[2]
    night = "--night" in sys.argv
    width_dp = 320
    if "--width-dp" in sys.argv:
        width_dp = float(sys.argv[sys.argv.index("--width-dp") + 1])
    root = ET.parse(src).getroot()
    vb = [float(v) for v in root.get("viewBox").split()]
    height_dp = width_dp * vb[3] / vb[2]
    conv = Converter(root, night)
    tx, ty = -vb[0], -vb[1]
    depth = 1
    if tx or ty:
        conv.emit(f'<group android:translateX="{fmt(tx)}" android:translateY="{fmt(ty)}">', depth)
        depth += 1
    for child in root:
        conv.walk(child, {}, depth, 1.0)
    if tx or ty:
        conv.emit("</group>", 1)
    body = "\n".join(conv.out)
    origin = src.replace("\\", "/").split("/")[-1]
    xml = (
        '<?xml version="1.0" encoding="utf-8"?>\n'
        f"<!-- Generated from site-11ty/src/assets/asset/{origin} (unDraw, undraw.co, free licence)"
        f"{' with lighter greys for the dark theme' if night else ''}. -->\n"
        '<vector xmlns:android="http://schemas.android.com/apk/res/android"\n'
        f'    android:width="{fmt(width_dp)}dp"\n'
        f'    android:height="{fmt(height_dp)}dp"\n'
        f'    android:viewportWidth="{fmt(vb[2])}"\n'
        f'    android:viewportHeight="{fmt(vb[3])}">\n'
        f"{body}\n"
        "</vector>\n"
    )
    with open(dst, "w", encoding="utf-8", newline="\n") as f:
        f.write(xml)


if __name__ == "__main__":
    main()
