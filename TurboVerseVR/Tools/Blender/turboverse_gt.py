"""Builds the TurboVerse GT hero car for Unity.

Run headless from the Unity project folder:
  blender -b --factory-startup --python Tools/Blender/turboverse_gt.py -- \
      --fbx Assets/RaceLegends/Resources/Cars/RL_TurboverseGT.fbx --preview Builds/CarPreview

Modelling space: X = car right, Y = car forward, Z = up, metres, road at Z = 0.
The FBX export bakes Unity's axes into the vertices: +Z forward, +X right, identity transforms.

Material zones are baked into a face-corner colour attribute. RGB is the zone colour (sRGB)
and alpha tells RL_Car how to shade it:
  255 paint  220 accent  190 glow  160 emissive  130 glass  100 metal  60 satin  20 rubber
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

def arg(name, default=None):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default

ZONES = {
    "paint":     ("FFFFFF", 255, (0.0, 0.085, 0.91)),
    "accent":    ("FFFFFF", 220, (1.0, 0.2, 0.01)),
    "glow":      ("FFFFFF", 190, (0.6, 0.2, 1.0)),
    "led_red":   ("FF1830", 160, None),
    "led_white": ("E6F3FF", 160, None),
    "led_amber": ("FF8A1E", 160, None),
    "glass":     ("0B1526", 130, None),
    "metal":     ("A7B2C0", 100, None),
    "gunmetal":  ("2C333D", 100, None),
    "carbon":    ("161A22", 60, None),
    "black":     ("0A0C11", 60, None),
    "caliper":   ("FF6A10", 60, None),
    "rubber":    ("1A1C21", 20, None),
}
MATS = {}

def srgb(hexcode):
    return tuple(int(hexcode[i:i + 2], 16) / 255 for i in (0, 2, 4))

def linear(c):
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)

def make_materials():
    for name, (hexcode, alpha, preview) in ZONES.items():
        m = bpy.data.materials.new("Z_" + name)
        m.use_nodes = True
        m.use_backface_culling = True
        bsdf = m.node_tree.nodes["Principled BSDF"]
        rgb = preview or linear(srgb(hexcode))
        bsdf.inputs["Base Color"].default_value = (*rgb, 1)
        bsdf.inputs["Roughness"].default_value = {255: .2, 220: .3, 190: .3, 160: .4, 130: .04, 100: .22, 60: .45, 20: .85}[alpha]
        if alpha == 255:
            bsdf.inputs["Coat Weight"].default_value = 1
        if alpha == 100:
            bsdf.inputs["Metallic"].default_value = .9
        if alpha in (160, 190):
            bsdf.inputs["Emission Color"].default_value = (*rgb, 1)
            bsdf.inputs["Emission Strength"].default_value = 5
        m.diffuse_color = (*rgb, 1)
        MATS[name] = m

def new_object(name, bm, slots):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    for z in slots:
        me.materials.append(MATS[z])
    return ob

def select_only(ob):
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob

def apply_modifiers(ob):
    select_only(ob)
    for m in list(ob.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)

# ------------------------------------------------------------------ body
# Half profiles (x, z), from underside centre round to roof centre:
# 0 floor centre, 1 floor edge, 2 chamfer, 3 rocker, 4 lower side, 5 widest, 6 shoulder,
# 7 fender top / beltline, 8 window base, 9 pillar / hood, 10 roof side, 11 roof centre.
KEYS = [
    (2.30, [(0, .16), (.50, .16), (.62, .17), (.68, .22), (.70, .30), (.69, .37), (.62, .43), (.52, .455), (.40, .44), (.26, .43), (.11, .43), (0, .43)]),
    (2.12, [(0, .13), (.70, .13), (.84, .15), (.88, .22), (.90, .33), (.91, .45), (.89, .58), (.78, .65), (.60, .60), (.40, .54), (.15, .525), (0, .525)]),
    (1.70, [(0, .12), (.73, .12), (.92, .14), (.96, .22), (.99, .36), (1.0, .53), (.98, .74), (.84, .87), (.64, .80), (.42, .64), (.15, .615), (0, .615)]),
    (1.30, [(0, .12), (.75, .12), (.94, .14), (.98, .22), (1.01, .36), (1.02, .54), (.99, .77), (.85, .92), (.64, .83), (.42, .69), (.15, .665), (0, .665)]),
    (0.95, [(0, .12), (.76, .12), (.93, .14), (.96, .22), (.98, .36), (.99, .54), (.96, .74), (.83, .85), (.62, .81), (.46, .80), (.18, .795), (0, .795)]),
    (0.55, [(0, .12), (.78, .12), (.93, .14), (.95, .22), (.95, .36), (.95, .54), (.90, .71), (.76, .79), (.58, .82), (.50, .97), (.22, 1.02), (0, 1.025)]),
    (0.10, [(0, .12), (.79, .12), (.94, .14), (.95, .22), (.93, .36), (.94, .54), (.89, .72), (.75, .79), (.58, .81), (.50, 1.03), (.22, 1.10), (0, 1.11)]),
    (-0.45, [(0, .12), (.80, .12), (.95, .14), (.95, .22), (.93, .36), (.97, .55), (.95, .75), (.82, .83), (.56, .85), (.46, 1.0), (.20, 1.065), (0, 1.075)]),
    (-1.00, [(0, .12), (.80, .12), (.98, .14), (1.0, .22), (1.03, .36), (1.07, .55), (1.06, .82), (.92, .95), (.58, .93), (.42, .94), (.20, .955), (0, .955)]),
    (-1.35, [(0, .12), (.80, .12), (.99, .14), (1.02, .22), (1.05, .36), (1.09, .56), (1.08, .84), (.93, .99), (.68, .94), (.46, .925), (.20, .92), (0, .92)]),
    (-1.90, [(0, .14), (.78, .14), (.95, .16), (.99, .24), (1.02, .38), (1.05, .57), (1.04, .84), (.90, .95), (.66, .915), (.46, .905), (.20, .90), (0, .90)]),
    (-2.25, [(0, .21), (.74, .21), (.90, .23), (.94, .29), (.97, .41), (.99, .58), (.97, .82), (.86, .89), (.64, .895), (.44, .895), (.20, .89), (0, .89)]),
]
SECTION_Y = [2.30, 2.24, 2.12, 1.98, 1.84, 1.70, 1.55, 1.40, 1.25, 1.10, 0.95, 0.80, 0.65, 0.50, 0.32, 0.15,
             -0.02, -0.20, -0.40, -0.60, -0.80, -0.95, -1.10, -1.25, -1.40, -1.55, -1.70, -1.85, -2.00, -2.13, -2.25]
BODY_SLOTS = ["paint", "carbon", "black", "glass", "accent"]

def catmull(p0, p1, p2, p3, t):
    return .5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t)

def section(y):
    ys = [k[0] for k in KEYS]
    if y >= ys[0]:
        return [Vector(p) for p in KEYS[0][1]]
    if y <= ys[-1]:
        return [Vector(p) for p in KEYS[-1][1]]
    i = max(n for n in range(len(ys) - 1) if ys[n] >= y)
    t = (ys[i] - y) / (ys[i] - ys[i + 1])
    out = []
    for j in range(12):
        p = [Vector(KEYS[max(0, min(len(KEYS) - 1, i + d))][1][j]) for d in (-1, 0, 1, 2)]
        v = catmull(*p, t)
        out.append(Vector((0 if j in (0, 11) else max(0, v.x), v.y)))
    return out

def intake(y):
    return math.sin((y + .85) / 1.1 * math.pi) ** .7 * .11 if -.85 < y < .25 else 0

def body_zone(y, j):
    if j <= 1:
        return "black"
    if j == 2:
        return "carbon"
    if j in (3, 4):
        return "black" if y > 2.05 else "paint"
    if j in (5, 6, 7):
        return "paint"
    if j == 8:
        return "glass" if -.62 < y < .75 else "paint"
    if .30 < y < .93:
        return "glass"
    if -.62 < y <= .30:
        return "black"
    if -1.02 < y <= -.62:
        return "glass"
    return "paint"

def build_body(name, levels):
    bm = bmesh.new()
    crease = bm.edges.layers.float.new("crease_edge")
    rings = []
    for y in SECTION_Y:
        half = section(y)
        dip = intake(y)
        half[3].x -= dip * .7
        half[4].x -= dip
        ring = [Vector((p.x, y, p.y)) for p in half] + [Vector((-p.x, y, p.y)) for p in reversed(half[1:11])]
        rings.append([bm.verts.new(v) for v in ring])
    n = len(rings[0])
    for i in range(len(rings) - 1):
        ymid = (SECTION_Y[i] + SECTION_Y[i + 1]) / 2
        for k in range(n):
            f = bm.faces.new((rings[i][k], rings[i + 1][k], rings[i + 1][(k + 1) % n], rings[i][(k + 1) % n]))
            f.material_index = BODY_SLOTS.index(body_zone(ymid, k if k <= 10 else 21 - k))
    sharp = {5: 1.0, 6: 1.0, 7: .5, 8: .6, 3: .5, 2: .4, 1: .7}
    for i in range(len(rings) - 1):
        for k in range(n):
            point = k if k <= 11 else 22 - k
            if point in sharp:
                e = bm.edges.get((rings[i][k], rings[i + 1][k]))
                if e:
                    e[crease] = sharp[point]
    for ring, zone, insets in ((rings[0], "paint", (.03, .05)), (rings[-1], "paint", (.06, .12))):
        cap = bm.faces.new(ring)
        cap.material_index = BODY_SLOTS.index(zone)
        for e in cap.edges:
            e[crease] = .85
        for t in insets:
            for f in bmesh.ops.inset_region(bm, faces=[cap], thickness=t, depth=0)["faces"]:
                f.material_index = BODY_SLOTS.index(zone)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = new_object(name, bm, BODY_SLOTS)
    if levels:
        sub = ob.modifiers.new("Subdivide", "SUBSURF")
        sub.levels = sub.render_levels = levels
        apply_modifiers(ob)
    return ob

def cut_wheel_wells(body):
    cutters = []
    for y, r in ((1.38, .46), (-1.32, .47)):
        for s in (-1, 1):
            bm = bmesh.new()
            bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=48, radius1=r, radius2=r, depth=1.0)
            bmesh.ops.transform(bm, matrix=Matrix.Translation((s * 1.05, y, .37)) @ Matrix.Rotation(math.pi / 2, 4, "Y"), verts=bm.verts)
            cutters.append(new_object("Cutter", bm, ["black"]))
    for c in cutters:
        mod = body.modifiers.new("Arch", "BOOLEAN")
        mod.operation, mod.solver, mod.object, mod.material_mode = "DIFFERENCE", "EXACT", c, "TRANSFER"
        apply_modifiers(body)
    for c in cutters:
        bpy.data.objects.remove(c)

# ------------------------------------------------------------------ primitives
DETAIL_SLOTS = ["paint", "accent", "carbon", "black", "led_red", "led_white", "led_amber", "glow", "metal", "gunmetal", "glass"]

def faces_of(verts):
    return list({f for v in verts for f in v.link_faces})

def paint_faces(faces, slots, zone):
    for f in faces:
        f.material_index = slots.index(zone)

def box(bm, zone, center, size, rot=(0, 0, 0), slots=DETAIL_SLOTS):
    verts = bmesh.ops.create_cube(bm, size=1)["verts"]
    r = Matrix.Rotation(math.radians(rot[2]), 4, "Z") @ Matrix.Rotation(math.radians(rot[1]), 4, "Y") @ Matrix.Rotation(math.radians(rot[0]), 4, "X")
    bmesh.ops.transform(bm, matrix=Matrix.Translation(center) @ r @ Matrix.Diagonal((*size, 1)), verts=verts)
    paint_faces(faces_of(verts), slots, zone)
    return verts

def loft(bm, zone, rings, cap=True, slots=DETAIL_SLOTS, orient=True):
    vs = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(rings[0])
    faces = []
    for i in range(len(vs) - 1):
        for k in range(n):
            faces.append(bm.faces.new((vs[i][k], vs[i][(k + 1) % n], vs[i + 1][(k + 1) % n], vs[i + 1][k])))
    if cap:
        faces.append(bm.faces.new(vs[0]))
        faces.append(bm.faces.new(list(reversed(vs[-1]))))
    paint_faces(faces, slots, zone)
    if orient:
        bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces

def revolve(bm, zone, profile, segments, slots):
    """Revolves (radius, x) points around the X axis. Profiles running towards +x at the outer
    radius, or towards the axis on a +x facing wall, produce outward facing normals."""
    vs = []
    for s in range(segments):
        a = s / segments * math.tau
        vs.append([bm.verts.new((x, math.cos(a) * r, math.sin(a) * r)) for r, x in profile])
    faces = []
    for s in range(segments):
        for k in range(len(profile) - 1):
            faces.append(bm.faces.new((vs[s][k], vs[(s + 1) % segments][k], vs[(s + 1) % segments][k + 1], vs[s][k + 1])))
    paint_faces(faces, slots, zone)
    return faces

def sweep(path, section):
    """Rings of a (dx, dn) cross-section swept along a YZ path at fixed x."""
    rings = []
    for i, p in enumerate(path):
        a, b = Vector(path[max(0, i - 1)]), Vector(path[min(len(path) - 1, i + 1)])
        t = (b - a).normalized()
        n = Vector((0, -t.z, t.y))
        rings.append([Vector(p) + Vector((dx, 0, 0)) + n * dn for dx, dn in section])
    return rings

def decal(bm, zone, body, corner, du, dv, direction, nu=8, nv=2, lift=.004):
    c, u, v = Vector(corner), Vector(du), Vector(dv)
    patch(bm, zone, body, (c, c + u, c + u + v, c + v), direction, nu, nv, lift)

def patch(bm, zone, body, corners, direction, nu=8, nv=2, lift=.004):
    """Projects a bilinear patch onto the body so trims and lights follow its surface."""
    a, b, c, d = (Vector(p) for p in corners)
    direction = Vector(direction).normalized()
    grid = []
    for i in range(nu + 1):
        row = []
        for j in range(nv + 1):
            o = a.lerp(b, i / nu).lerp(d.lerp(c, i / nu), j / nv) - direction * 3
            hit, loc, nor, _ = body.ray_cast(o, direction)
            row.append(bm.verts.new(loc + nor * lift) if hit else None)
        grid.append(row)
    for i in range(nu):
        for j in range(nv):
            q = (grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])
            if None in q:
                continue
            f = bm.faces.new(q)
            f.material_index = DETAIL_SLOTS.index(zone)
            f.normal_update()
            if f.normal.dot(direction) > 0:
                f.normal_flip()

def bevelled(ob, width):
    if width:
        bv = ob.modifiers.new("Bevel", "BEVEL")
        bv.width, bv.segments, bv.limit_method, bv.angle_limit = width, 2, "ANGLE", math.radians(30)
    apply_modifiers(ob)
    return ob

# ------------------------------------------------------------------ body details
def details(body):
    parts = []
    bpy.context.view_layer.update()

    # Rear wing on swan-neck pylons, painted endplates and an orange gurney.
    bm = bmesh.new()
    chord = [(0, 0), (.05, .022), (.17, .031), (.29, .019), (.38, 0), (.29, -.005), (.17, -.008), (.05, -.006)]
    pitch = Matrix.Rotation(math.radians(-9), 3, "X")
    loft(bm, "carbon", [[Vector((x, -1.84, 1.2)) + pitch @ Vector((0, -c, t)) for c, t in chord] for x in (-.94, .94)])
    tip = Vector((0, -1.84, 1.2)) + pitch @ Vector((0, -.38, 0))
    box(bm, "accent", tip + Vector((0, 0, .014)), (1.88, .012, .03))
    for s in (-1, 1):
        plate = [(-1.78, 1.13), (-1.82, 1.29), (-2.18, 1.31), (-2.25, 1.19), (-2.14, 1.1)]
        loft(bm, "paint", [[Vector((s * x, y, z)) for y, z in plate] for x in (.94, .962)])
        loft(bm, "carbon", sweep([(s * .42, -1.24, .9), (s * .42, -1.38, 1.04), (s * .42, -1.54, 1.2), (s * .42, -1.7, 1.27), (s * .42, -1.86, 1.235)],
                                 ((-.014, -.05), (.014, -.05), (.014, .05), (-.014, .05))))
    parts.append(bevelled(new_object("Wing", bm, DETAIL_SLOTS), .005))

    # Splitter, diffuser, exhaust tips, mirrors and intake blades.
    bm = bmesh.new()
    box(bm, "carbon", Vector((0, 2.17, .135)), (1.74, .36, .035))
    box(bm, "accent", Vector((0, 2.345, .14)), (1.56, .018, .022))
    for s in (-1, 1):
        box(bm, "carbon", Vector((s * .83, 2.12, .2)), (.02, .3, .12), (0, 0, s * 6))
    box(bm, "carbon", Vector((0, -2.02, .19)), (1.62, .42, .03), (-14, 0, 0))
    for x in (-.62, -.42, -.22, .22, .42, .62):
        box(bm, "carbon", Vector((x, -2.06, .2)), (.02, .38, .1), (-14, 0, 0))
    for s in (-1, 1):
        mirror = bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=1)["verts"]
        bmesh.ops.transform(bm, matrix=Matrix.Translation((s * 1.0, .6, .9)) @ Matrix.Diagonal((.1, .15, .06, 1)), verts=mirror)
        paint_faces(faces_of(mirror), DETAIL_SLOTS, "paint")
        box(bm, "carbon", Vector((s * .8, .64, .86)), (.26, .045, .028))
        box(bm, "black", Vector((s * 1.0, .53, .9)), (.17, .02, .08))
    parts.append(bevelled(new_object("Aero", bm, DETAIL_SLOTS), .006))

    bm = bmesh.new()
    for s in (-1, 1):
        profile = [(.085, -2.10), (.085, -2.33), (.075, -2.36), (.062, -2.36), (.062, -2.2)]
        vs = []
        for k in range(24):
            a = k / 24 * math.tau
            vs.append([bm.verts.new((s * .24 + math.cos(a) * r, y, .34 + math.sin(a) * r)) for r, y in profile])
        faces = []
        for k in range(24):
            for q in range(len(profile) - 1):
                faces.append(bm.faces.new((vs[k][q], vs[k][q + 1], vs[(k + 1) % 24][q + 1], vs[(k + 1) % 24][q])))
        paint_faces(faces, DETAIL_SLOTS, "metal")
        core = bm.faces.new([bm.verts.new((s * .24 + math.cos(k / 24 * math.tau) * .062, -2.34, .34 + math.sin(k / 24 * math.tau) * .062)) for k in range(24)])
        core.material_index = DETAIL_SLOTS.index("glow")
        core.normal_update()
        if core.normal.y > 0:
            core.normal_flip()
    parts.append(bevelled(new_object("Exhausts", bm, DETAIL_SLOTS), 0))

    # Wheel arch flares.
    bm = bmesh.new()
    for y, r, out in ((1.38, .45, 1.04), (-1.32, .46, 1.11)):
        for s in (-1, 1):
            path = []
            for k in range(17):
                a = math.radians(-10 + k * 200 / 16)
                path.append((math.cos(a), math.sin(a)))
            rings = [[Vector((s * x, y + c * (r + dr), .37 + sn * (r + dr))) for x, dr in ((out - .2, 0), (out, 0), (out + .015, .055), (out - .12, .075))] for c, sn in path]
            loft(bm, "paint", rings, cap=True)
    parts.append(bevelled(new_object("Arches", bm, DETAIL_SLOTS), 0))

    # Surface decals: lights, intakes, vents and trims.
    bm = bmesh.new()
    down, back, ahead = (0, 0, -1), (0, 1, 0), (0, -1, 0)
    decal(bm, "black", body, (-.86, -2.4, .22), (1.72, 0, 0), (0, 0, .38), back, 18, 5)
    patch(bm, "paint", body, ((-.36, -2.4, .62), (.36, -2.4, .62), (.2, -2.4, .44), (-.2, -2.4, .44)), back, 6, 2, .007)
    decal(bm, "led_red", body, (-.94, -2.4, .755), (1.88, 0, 0), (0, 0, .04), back, 28, 1, .006)
    for s in (-1, 1):
        x0 = .87 if s > 0 else -.93
        decal(bm, "led_red", body, (x0, -2.4, .52), (.06, 0, 0), (0, 0, .27), back, 1, 3, .006)
        decal(bm, "gunmetal", body, (s * .42, -2.4, .3), (s * .38, 0, 0), (0, 0, .22), back, 5, 3, .007)
        decal(bm, "accent", body, (s * .80, -2.4, .25), (s * .07, 0, .3), (s * .035, 0, 0), back, 3, 1, .008)
        decal(bm, "black", body, (s * .30, 2.6, .17), (s * .42, 0, 0), (0, 0, .17), ahead, 6, 3)
        decal(bm, "gunmetal", body, (s * .34, 2.6, .19), (s * .34, 0, 0), (0, 0, .12), ahead, 5, 2, .006)
        lamp = (0, -.42, -.91)
        patch(bm, "black", body, ((s * .36, 2.25, .6), (s * .9, 2.07, .6), (s * .95, 1.88, .6), (s * .46, 2.1, .6)), lamp, 10, 3)
        patch(bm, "led_white", body, ((s * .39, 2.235, .6), (s * .9, 2.06, .6), (s * .91, 2.025, .6), (s * .41, 2.2, .6)), lamp, 10, 1, .007)
        patch(bm, "led_amber", body, ((s * .5, 2.115, .6), (s * .92, 1.965, .6), (s * .93, 1.94, .6), (s * .52, 2.09, .6)), lamp, 8, 1, .008)
        decal(bm, "black", body, (s * .18, 1.45, 2), (s * .28, 0, 0), (s * .04, .32, 0), down, 4, 4)
        decal(bm, "accent", body, (s * 3, -.85, .165), (0, 1.9, 0), (0, 0, .035), (-s, 0, 0), 14, 1, .005)
        side = (-s, 0, 0)
        patch(bm, "black", body, ((s * 3, .3, .63), (s * 3, -.74, .56), (s * 3, -.74, .24), (s * 3, -.02, .25)), side, 12, 5)
        for k in range(3):
            y = -.08 - k * .2
            patch(bm, "accent", body, ((s * 3, y, .52), (s * 3, y - .035, .52), (s * 3, y - .14, .28), (s * 3, y - .105, .28)), side, 1, 4, .008)
    decal(bm, "black", body, (-.24, 2.6, .18), (.48, 0, 0), (0, 0, .13), ahead, 6, 2)
    for k in range(7):
        y = -1.12 - k * .1
        decal(bm, "carbon", body, (-.34 + k * .02, y, 2), (.68 - k * .04, 0, 0), (0, -.045, 0), down, 6, 1, .005)
    parts.append(new_object("Decals", bm, DETAIL_SLOTS))
    return parts

# ------------------------------------------------------------------ wheel parts
WHEEL_SLOTS = ["rubber", "gunmetal", "metal", "black", "caliper"]
WHEEL_R = .37

def wheel():
    S = WHEEL_SLOTS
    bm = bmesh.new()
    tyre = [(.27, -.15), (.32, -.162), (.355, -.155), (.37, -.125), (.37, -.06), (.362, -.055), (.362, -.035), (.37, -.03),
            (.37, .03), (.362, .035), (.362, .055), (.37, .06), (.37, .125), (.355, .155), (.32, .162), (.27, .15)]
    revolve(bm, "rubber", tyre, 48, S)
    revolve(bm, "black", [(.268, .15), (.268, -.14)], 48, S)
    revolve(bm, "metal", [(.272, .146), (.272, .163), (.255, .163), (.255, .15)], 48, S)
    revolve(bm, "metal", [(.08, -.03), (.225, -.03), (.225, 0), (.08, 0)], 36, S)
    for k in range(10):
        a = k / 10 * math.tau
        d = Vector((0, math.cos(a), math.sin(a)))
        side = Vector((0, -math.sin(a), math.cos(a)))
        rings = []
        for r, x, w, t, twist in ((.07, .125, .03, .04, 0), (.17, .14, .022, .03, .012), (.258, .148, .016, .022, .02)):
            c = d * r + Vector((x, 0, 0)) + side * twist
            rings.append([c + side * w + Vector((t / 2, 0, 0)), c - side * w + Vector((t / 2, 0, 0)),
                          c - side * w - Vector((t / 2, 0, 0)), c + side * w - Vector((t / 2, 0, 0))])
        loft(bm, "gunmetal", rings, slots=S)
    revolve(bm, "gunmetal", [(.085, .08), (.085, .125), (.06, .145), (.0001, .145)], 24, S)
    revolve(bm, "metal", [(.034, .146), (.03, .152), (.0001, .152)], 16, S)
    return bevelled(new_object("Wheel", bm, S), 0)

def wheel_lod():
    """Distant rivals: tyre, dark barrel and a flat gunmetal rim face, no spokes."""
    S = WHEEL_SLOTS
    bm = bmesh.new()
    revolve(bm, "rubber", [(.27, -.15), (.355, -.155), (.37, -.1), (.37, .1), (.355, .155), (.27, .15)], 16, S)
    revolve(bm, "black", [(.268, .15), (.268, -.14)], 16, S)
    revolve(bm, "gunmetal", [(.27, .148), (.0001, .148)], 16, S)
    return bevelled(new_object("WheelLOD", bm, S), 0)

def caliper():
    bm = bmesh.new()
    rings = []
    for k in range(9):
        a = math.radians(100 + k * 8)
        c, s = math.cos(a), math.sin(a)
        rings.append([Vector((x, c * r, s * r)) for x, r in ((.008, .15), (.07, .15), (.07, .24), (.008, .24))])
    loft(bm, "caliper", rings, slots=["caliper"])
    return bevelled(new_object("Caliper", bm, ["caliper"]), .008)

def hover_pod():
    S = ["carbon", "glow", "gunmetal"]
    bm = bmesh.new()
    prof = [(.0001, .03), (.12, .028), (.25, .0), (.32, -.05), (.34, -.1), (.31, -.14), (.22, -.17)]
    vs = [[bm.verts.new((math.cos(k / 32 * math.tau) * r * .85, math.sin(k / 32 * math.tau) * r * 1.2, z)) for r, z in prof] for k in range(32)]
    faces = []
    for k in range(32):
        for q in range(len(prof) - 1):
            f = bm.faces.new((vs[k][q], vs[k][q + 1], vs[(k + 1) % 32][q + 1], vs[(k + 1) % 32][q]))
            f.material_index = S.index("gunmetal" if q < 3 else "carbon")
            faces.append(f)
    glow = bm.faces.new([vs[k][-1] for k in range(32)])
    glow.material_index = S.index("glow")
    faces.append(glow)
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    band = [[Vector((math.cos(k / 32 * math.tau) * r * .85, math.sin(k / 32 * math.tau) * r * 1.2, z)) for k in range(32)] for r, z in ((.345, -.11), (.345, -.075))]
    loft(bm, "glow", band, cap=False, slots=S, orient=False)
    ob = bevelled(new_object("HoverPod", bm, S), 0)
    me = ob.data
    for p in me.polygons:
        if p.material_index == S.index("glow") and p.center.z > -.16:
            centre = Vector((p.center.x, p.center.y, 0))
            if p.normal.dot(centre) < 0:
                p.flip()
    return ob

def wheel_blur():
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    centre = bm.verts.new((.166, 0, 0))
    ring = [bm.verts.new((.166, math.cos(k / 40 * math.tau) * .262, math.sin(k / 40 * math.tau) * .262)) for k in range(40)]
    for k in range(40):
        f = bm.faces.new((centre, ring[k], ring[(k + 1) % 40]))
        for loop in f.loops:
            loop[uv].uv = (loop.vert.co.y / .524 + .5, loop.vert.co.z / .524 + .5)
    return new_object("WheelBlur", bm, ["metal"])

# ------------------------------------------------------------------ assembly
def join(target, others):
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in others:
        o.select_set(True)
    select_only(target)
    for o in others:
        o.select_set(True)
    bpy.ops.object.join()
    return target

def smooth(ob, angle):
    select_only(ob)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle), keep_sharp_edges=True)

def bake_colours(ob):
    me = ob.data
    attr = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    zones = [m.name[2:] for m in me.materials]
    for poly in me.polygons:
        hexcode, alpha, _ = ZONES[zones[poly.material_index]]
        value = (*srgb(hexcode), alpha / 255)
        for li in poly.loop_indices:
            attr.data[li].color_srgb = value
    me.color_attributes.active_color = attr
    me.color_attributes.render_color_index = me.color_attributes.active_color_index

WHEELS = {"Wheel_FL": (-.88, 1.38), "Wheel_FR": (.88, 1.38), "Wheel_RL": (-.94, -1.32), "Wheel_RR": (.94, -1.32)}

def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    make_materials()
    meshes = []
    for name, levels in (("Body", 2), ("BodyLOD1", 1), ("BodyLOD2", 0)):
        body = build_body(name, levels)
        cut_wheel_wells(body)
        join(body, details(body))
        smooth(body, 34)
        meshes.append(body)
    for make in (wheel, wheel_lod, caliper, hover_pod):
        ob = make()
        smooth(ob, 40)
        meshes.append(ob)
    meshes.append(wheel_blur())
    for ob in meshes:
        bake_colours(ob)
    empties = []
    for name, (x, y) in WHEELS.items():
        empties.append(empty(name, (x, y, WHEEL_R)))
    for name, x in (("Exhaust_L", -.24), ("Exhaust_R", .24)):
        empties.append(empty(name, (x, -2.36, .34)))
    return meshes, empties

def empty(name, co):
    e = bpy.data.objects.new(name, None)
    e.location = co
    bpy.context.collection.objects.link(e)
    return e

def report(meshes):
    for ob in meshes:
        ob.data.calc_loop_triangles()
        lo = Vector([min(v.co[i] for v in ob.data.vertices) for i in range(3)])
        hi = Vector([max(v.co[i] for v in ob.data.vertices) for i in range(3)])
        print("PART %-10s tris %6d  min %s  max %s" % (ob.name, len(ob.data.loop_triangles), tuple(round(c, 3) for c in lo), tuple(round(c, 3) for c in hi)))

# ------------------------------------------------------------------ preview and export
def preview(folder, meshes, empties, engine):
    os.makedirs(folder, exist_ok=True)
    by_name = {m.name: m for m in meshes}
    for name in ("BodyLOD1", "BodyLOD2", "HoverPod", "WheelBlur", "Wheel", "WheelLOD", "Caliper"):
        by_name[name].hide_render = True
    for e in empties:
        if e.name in WHEELS:
            for src in (by_name["Wheel"], by_name["Caliper"]):
                dup = bpy.data.objects.new(src.name + "_" + e.name, src.data)
                bpy.context.collection.objects.link(dup)
                dup.location = e.location
                dup.rotation_euler = (0, 0, 0 if e.location.x > 0 else math.pi)
    scene = bpy.context.scene
    scene.render.engine = engine
    if engine == "CYCLES":
        scene.cycles.samples = 48
        scene.cycles.device = "CPU"
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.view_settings.view_transform = "AgX"
    world = bpy.data.worlds.new("Sky")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (.45, .6, .9, 1)
    bg.inputs[1].default_value = .7
    bpy.ops.mesh.primitive_plane_add(size=80)
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Asphalt")
    gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.035, .04, .05, 1)
    gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .45
    ground.data.materials.append(gm)
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 3.5
    sun.rotation_euler = (math.radians(48), math.radians(12), math.radians(150))
    bpy.context.collection.objects.link(sun)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    views = {
        "rear34": ((4.4, -6.4, 2.2), (0, -.4, .6), 42),
        "chase": ((0, -8.4, 2.6), (0, 1.5, .55), 30),
        "side": ((9.5, 0, .8), (0, 0, .6), 38),
        "top": ((0, 0, 12), (0, 0, 0), 32),
        "front34": ((-4.6, 6.0, 1.5), (0, .3, .5), 42),
    }
    for name, (loc, target, lens) in views.items():
        cam.location = loc
        cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = lens
        scene.render.filepath = os.path.join(folder, name + ".png")
        bpy.ops.render.render(write_still=True)

def export(path, meshes, empties):
    """bake_space_transform writes Unity's axes into the vertices, so every part imports with an
    identity rotation: Blender +Y (nose) becomes Unity +Z and Blender +X stays car right."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for ob in meshes + empties:
        ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "EMPTY"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", use_mesh_modifiers=True,
                             mesh_smooth_type="OFF", use_triangles=True, colors_type="SRGB",
                             add_leaf_bones=False, bake_anim=False, bake_space_transform=True)

if __name__ == "__main__":
    meshes, empties = build()
    report(meshes)
    fbx, folder = arg("--fbx"), arg("--preview")
    if fbx:
        export(os.path.abspath(fbx), meshes, empties)
        print("EXPORTED", fbx)
    if folder:
        preview(os.path.abspath(folder), meshes, empties, arg("--engine", "BLENDER_EEVEE"))
        print("PREVIEW", folder)
