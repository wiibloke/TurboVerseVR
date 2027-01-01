"""Builds the TurboVerse GT driver's cabin for Unity.

  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/turboverse_cockpit.py

Modelling space matches Unity: X right, Y up, Z forward, metres, with the driver's eye at the origin.
The cabin is a closed tub, so nothing outside the car shows below the windscreen and window line.

Everything is shaded by one material (Resources/Cockpit/RL_Cockpit.shader) from corner colours:
  R ambient occlusion   G zone index / 15   B light spilled from the cyan strips
"""
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector, kdtree
from mathutils.bvhtree import BVHTree

LEATHER, CARBON, METAL, GUNMETAL, CYAN, AMBER, SCREEN, WHITE, PAINT, BLACK, SUEDE, STRIPE, RED, MIRROR = range(14)
OUTPUT = "Assets/TurboVerse/Resources/Cockpit/RL_CockpitGT.fbx"

# Mirrored in CockpitInterior.cs, which mounts the wheel and the live displays.
WHEEL_AT, WHEEL_PITCH = (0, -.31, .58), 22
CENTRE_SCREEN = ((0, -.268, .812), 18, 0)
SIDE_SCREEN = ((.400, -.318, .766), 20, 22)


def lerp(a, b, t):
    return a + (b - a) * t


def smoothstep(a, b, v):
    t = max(0, min(1, (v - a) / (b - a)))
    return t * t * (3 - 2 * t)


def spline(points, per=5):
    """Catmull-Rom through points of any dimension."""
    out = []
    for i in range(len(points) - 1):
        a, b, c, d = points[max(0, i - 1)], points[i], points[i + 1], points[min(len(points) - 1, i + 2)]
        for s in range(per):
            t = s / per
            out.append(tuple(.5 * (2 * q + (r - o) * t + (2 * o - 5 * q + 4 * r - e) * t * t + (3 * q - o - 3 * r + e) * t ** 3)
                             for o, q, r, e in zip(a, b, c, d)))
    out.append(tuple(points[-1]))
    return out


def pose(at, pitch=0, yaw=0, roll=0):
    """Unity Euler(pitch, yaw, roll): positive pitch tips a panel's top away from the driver."""
    x, y, r = math.radians(pitch), math.radians(yaw), math.radians(roll)
    pitch_m = Matrix(((1, 0, 0), (0, math.cos(x), -math.sin(x)), (0, math.sin(x), math.cos(x))))
    yaw_m = Matrix(((math.cos(y), 0, math.sin(y)), (0, 1, 0), (-math.sin(y), 0, math.cos(y))))
    roll_m = Matrix(((math.cos(r), -math.sin(r), 0), (math.sin(r), math.cos(r), 0), (0, 0, 1)))
    turn = yaw_m @ pitch_m @ roll_m
    origin = Vector(at)
    return lambda v: origin + turn @ Vector(v)


HERE = pose((0, 0, 0))


class Body:
    def __init__(self, name):
        self.name = name
        self.verts, self.faces, self.zones = [], [], []

    def add(self, verts, faces, zones, toward=None):
        """Closed parts face outwards; open sheets face the given point."""
        mesh = bmesh.new()
        made = [mesh.verts.new(v) for v in verts]
        layer = mesh.faces.layers.int.new("zone")
        for face, zone in zip(faces, zones):
            corners = [made[i] for i in face]
            if len(set(corners)) < 3:
                continue
            mesh.faces.new(corners)[layer] = zone
        bmesh.ops.remove_doubles(mesh, verts=mesh.verts, dist=1e-6)
        bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces)
        mesh.normal_update()
        if toward is not None:
            target = Vector(toward)
            facing = sum(f.calc_area() * f.normal.dot((target - f.calc_center_median()).normalized()) for f in mesh.faces)
        else:
            facing = mesh.calc_volume(signed=True)
        if facing < 0:
            bmesh.ops.reverse_faces(mesh, faces=mesh.faces)
        base = len(self.verts)
        mesh.verts.index_update()
        self.verts += [v.co.copy() for v in mesh.verts]
        for f in mesh.faces:
            self.faces.append([base + v.index for v in f.verts])
            self.zones.append(f[layer])
        mesh.free()

    def grid(self, rows, zone, toward=(0, 0, 0)):
        width = len(rows[0])
        faces, zones = [], []
        for r in range(len(rows) - 1):
            for c in range(width - 1):
                a = r * width + c
                faces.append((a, a + 1, a + width + 1, a + width))
                zones.append(zone(r, c) if callable(zone) else zone)
        self.add([v for row in rows for v in row], faces, zones, toward)

    def loft(self, rings, zone, caps=(True, True), loop=False):
        """zone may be one index or one per ring gap; caps take the first and last zone."""
        n = len(rings[0])
        verts = [v for ring in rings for v in ring]
        gaps = len(rings) if loop else len(rings) - 1
        faces, zones = [], []
        for r in range(gaps):
            for i in range(n):
                a, b = r * n + i, r * n + (i + 1) % n
                c, d = ((r + 1) % len(rings)) * n + (i + 1) % n, ((r + 1) % len(rings)) * n + i
                faces.append((a, b, c, d))
                zones.append(zone(r, i) if callable(zone) else zone[r] if isinstance(zone, (list, tuple)) else zone)
        if not loop:
            for wanted, ring, z in ((caps[0], 0, 0), (caps[1], len(rings) - 1, -1)):
                if wanted:
                    faces.append(tuple(ring * n + i for i in range(n)))
                    zones.append(zone[z] if isinstance(zone, (list, tuple)) else zone(max(0, ring - 1), 0) if callable(zone) else zone)
        self.add(verts, faces, zones)

    def tube(self, path, width, zone, height=None, sides=10, place=HERE):
        """Round (or oval) bar along a path."""
        path = [Vector(q) for q in path]
        height = height or width
        rings = []
        for i, at in enumerate(path):
            ahead = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            side = ahead.cross(Vector((0, 1, 0)))
            side = side.normalized() if side.length > .05 else Vector((1, 0, 0))
            up = side.cross(ahead).normalized()
            w = width[i] if isinstance(width, list) else width
            h = height[i] if isinstance(height, list) else height
            rings.append([place(at + side * math.cos(a) * w + up * math.sin(a) * h)
                          for a in (k * math.tau / sides for k in range(sides))])
        self.loft(rings, zone)

    def lathe(self, profile, zone, place=HERE, sides=28):
        self.loft([[place((math.cos(k * math.tau / sides) * r, math.sin(k * math.tau / sides) * r, z)) for k in range(sides)]
                   for r, z in profile], zone)

    def torus(self, radius, tube, zone, place=HERE, segments=48, sides=8, squash=1):
        rings = []
        for i in range(segments):
            a = i * math.tau / segments
            t = tube(a) if callable(tube) else tube
            rings.append([place((math.sin(a) * (radius + math.cos(b) * t), math.cos(a) * (radius + math.cos(b) * t), math.sin(b) * t * squash))
                          for b in (k * math.tau / sides for k in range(sides))])
        self.loft(rings, zone, loop=True)

    def slab(self, size, zone, place=HERE, radius=.006, bevel=.003, face=None):
        """Rounded, bevelled plate; face optionally recolours the side nearest the driver."""
        w, h, d = size
        bevel = min(bevel, d * .45)
        rings = [(w - 2 * bevel, h - 2 * bevel, d / 2), (w, h, d / 2 - bevel), (w, h, -d / 2 + bevel), (w - 2 * bevel, h - 2 * bevel, -d / 2)]
        self.loft([rrect(a, b, radius, z, place) for a, b, z in rings], [zone, zone, zone if face is None else face])

    def pod(self, size, place, depth=.14, hood=0, body=LEATHER, ring=CARBON, floor=SCREEN, glow=CYAN, rim=.034, radius=.022):
        """Housing with a bevelled bezel, metal lip, dark recess, light line and sunken floor."""
        w, h = size
        spec = [(w + 2 * rim, h + 2 * rim, radius + .014, depth, body), (w + 2 * rim, h + 2 * rim, radius + .014, .010, body),
                (w + 2 * rim - .006, h + 2 * rim - .006, radius + .012, -.001, ring), (w + 2 * rim - .018, h + 2 * rim - .018, radius + .008, -.006, ring),
                (w + .018, h + .018, radius + .003, -.006, METAL), (w + .012, h + .012, radius, -.003, BLACK),
                (w + .007, h + .007, radius, .013, glow), (w + .001, h + .001, radius, .016, floor), (w, h, radius, .0165, floor)]
        rings = []
        for a, b, r, z, _ in spec:
            lip = hood if z < .012 and a > w + .02 else 0
            rings.append(rrect(a, b, r, z, place, lip, h))
        self.loft(rings, [s[4] for s in spec[:-1]])


def rrect(w, h, r, z, place=HERE, lip=0, span=1, n=5):
    r = min(r, w / 2 - 1e-4, h / 2 - 1e-4)
    out = []
    for cx, cy, start in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        for i in range(n + 1):
            a = math.radians(start + 90 * i / n)
            x, y = cx + math.cos(a) * r, cy + math.sin(a) * r
            out.append(place((x, y, z - lip * smoothstep(-.1, .55, y / span))))
    return out


# ------------------------------------------------------------------ cabin
HALF = .80


def dash(x, y, z, hump=0):
    """Wraps the dashboard section round the driver."""
    w = abs(x) / HALF
    return (x, y + hump * math.exp(-(x / .30) ** 2) + .012 * w * w, z - .14 * w ** 2.5)


def dash_z(x):
    return -.14 * (abs(x) / HALF) ** 2.5


def stations(half, count):
    return [lerp(-half, half, i / (count - 1)) for i in range(count)]


def dashboard(b):
    xs = stations(HALF, 57)
    pad = spline([(-.238, 1.22), (-.220, 1.12), (-.218, 1.00), (-.230, .92), (-.252, .872), (-.282, .862)], 4)
    b.grid([[dash(x, y, z, .010) for x in xs] for y, z in pad], LEATHER)
    fascia = spline([(-.282, .862), (-.296, .880), (-.340, .886), (-.392, .872), (-.415, .848)], 4)
    b.grid([[dash(x, y, z, .010 * (1 - i / (len(fascia) - 1))) for x in xs] for i, (y, z) in enumerate(fascia)], CARBON)
    lower = spline([(-.415, .848), (-.440, .838), (-.490, .852), (-.600, .915), (-.780, .99), (-1.16, 1.04)], 5)
    b.grid([[dash(x, y, z) for x in xs] for y, z in lower], LEATHER)
    fine = stations(.775, 49)
    b.tube([dash(x, -.284, .858, .010) for x in fine], .0045, METAL, sides=8)
    b.tube([dash(x, -.2955, .872, .010) for x in fine], .0032, CYAN, sides=6)
    b.tube([dash(x, -.4155, .845) for x in fine], .0045, METAL, sides=8)
    for row, (y, z) in enumerate(((-.2235, .955), (-.2255, .943))):
        for i in range(74):
            x = lerp(-.74, .74, (i + .5) / 74)
            if abs(x) > .30:
                a, c = Vector(dash(x - .0055, y, z, .010)), Vector(dash(x + .0055, y, z, .010))
                b.tube([a, c], .0013, AMBER if row == 0 else GUNMETAL, sides=4)

    at, pitch, yaw = CENTRE_SCREEN
    b.pod((.43, .135), pose(at, pitch, yaw), depth=.20, hood=.035, radius=.03)
    for side in (-1, 1):
        (x, y, z), pitch, yaw = SIDE_SCREEN
        b.pod((.185, .122), pose((side * x, y, z), pitch, side * yaw), depth=.14, hood=.014)
        x = side * .655
        vent = pose((x, -.338, .866 + dash_z(x) - .060), 16, side * 34)
        b.pod((.125, .078), vent, depth=.12, floor=BLACK, rim=.018, radius=.018)
        for n in range(5):
            place = lambda v, dy=-.030 + n * .015: vent((v[0], v[1] + dy, v[2] + .006))
            tilt = pose((0, 0, 0), -24)
            b.slab((.122, .0035, .020), GUNMETAL, lambda v, q=place: q(tilt((v[0], v[1], v[2]))), .0015, .001)
        b.slab((.006, .070, .012), METAL, lambda v: vent((v[0], v[1], v[2] - .002)), .002, .001)
        b.slab((.016, .012, .010), AMBER, lambda v: vent((v[0], v[1], v[2] - .008)), .003, .002)
    b.tube([(0, -.325, .615), (0, -.372, .735), (0, -.420, .86)], [.036, .044, .060], LEATHER, sides=20)
    b.torus(.040, .004, METAL, pose((0, -.332, .632), WHEEL_PITCH))
    for side in (-1, 1):
        b.tube([(side * .035, -.335, .655), (side * .10, -.322, .645), (side * .150, -.312, .635)], [.006, .005, .0075], GUNMETAL, sides=8)
        b.tube([(side * .150, -.312, .635), (side * .168, -.3085, .631)], .0085, METAL, sides=10)


def bonnet(b):
    xs = sorted(set([round(v, 4) for v in stations(1.0, 45)] + [s * v for s in (-1, 1) for v in (.115, .125, .185, .195)]))
    zs = [1.30 + 1.45 * i / 20 for i in range(21)]

    def height(x, z):
        t, a = (z - 1.30) / 1.45, abs(x)
        y = -.262 - .030 * t - .155 * t ** 3
        y += .020 * (1 - smoothstep(.27, .33, a)) * smoothstep(0, .15, t)
        y += .080 * math.exp(-((a - .79) / .15) ** 2) * math.exp(-((t - .45) / .42) ** 2)
        return y - .55 * smoothstep(.90, 1.02, a) ** 2

    rows = [[(x, height(x, z), z - .10 * (abs(x) / 1.0) ** 3 * (z - 1.3)) for x in xs] for z in zs]
    front = rows[-1]
    rows += [[(x * .99, y - .10, z + .05) for x, y, z in front], [(x * .98, y - .62, z + .02) for x, y, z in front]]
    b.grid(rows, lambda r, c: STRIPE if .124 < abs((xs[c] + xs[c + 1]) / 2) < .186 else PAINT, (0, 6, 0))
    scuttle = stations(1.0, 41)
    b.grid([[dash(max(-HALF, min(HALF, x)), -.238, 1.22, .010) for x in scuttle],
            [(x, -.276, 1.255 - .10 * abs(x) ** 2.5) for x in scuttle], [(x, height(x, 1.3) - .004, 1.305) for x in scuttle]], BLACK, (0, 6, .5))
    for side in (-1, 1):
        for n in range(4):
            z = 1.62 + n * .075
            b.slab((.13, .012, .05), BLACK, pose((side * .40, height(.40, z) + .004, z), 20), .004, .002)


def doors(b):
    zs = [lerp(1.16, -.64, i / 36) for i in range(37)]
    for side in (-1, 1):
        def section(z):
            belt = -.200 + .05 * smoothstep(.9, -.6, z)
            arm = smoothstep(.62, .40, z) * smoothstep(-.62, -.42, z)
            pts = [(1.02, -.95), (1.02, -.34), (.96, belt - .045), (.86, belt - .004), (.812, belt), (.785, belt - .010), (.774, belt - .034),
                   (.770, belt - .040), (.768, belt - .047), (.762, -.318), (lerp(.757, .710, arm), -.336), (lerp(.754, .665, arm), -.342),
                   (lerp(.752, .645, arm), -.356), (lerp(.752, .652, arm), -.392), (lerp(.754, .735, arm), -.425), (.762, -.52), (.768, -.80), (.768, -1.17)]
            return [(side * x, y, z) for x, y in pts]
        zones = [PAINT, PAINT, BLACK, LEATHER, LEATHER, LEATHER, GUNMETAL, CYAN, CARBON, SUEDE, SUEDE, SUEDE, SUEDE, LEATHER, LEATHER, LEATHER, LEATHER]
        rows = [section(z) for z in zs]
        inner = [row[3:] for row in rows]
        b.grid(inner, lambda r, c: zones[c + 3], (0, -.2, .2))
        b.grid([row[:4] for row in rows], lambda r, c: zones[c], (side * 6, 3, 0))
        b.tube(spline([(side * .752, -.272, .60), (side * .715, -.268, .57), (side * .706, -.272, .47), (side * .715, -.278, .37), (side * .752, -.284, .34)], 5),
               .0085, METAL, sides=10)
        for n in range(3):
            b.slab((.030, .018, .008), GUNMETAL, pose((side * .690, -.334, .34 - n * .045), 78), .004, .002, METAL)
        # Solid liner behind the trim: undercuts seen edge-on end here, not on the road.
        b.grid([[(side * .80, y, z) for z in (1.16, .7, .3, -.1, -.64)] for y in (-.26, -.6, -1.17)], BLACK, (0, -.2, .2))
        speaker = pose((side * .762, -.60, .62), 0, side * 90)
        b.lathe([(.082, .02), (.082, -.006), (.074, -.011), (.070, -.006), (0, .004)], [GUNMETAL, METAL, METAL, BLACK], speaker)
        for r in (.018, .036, .054):
            b.torus(r, .0022, GUNMETAL, lambda v: speaker((v[0], v[1], v[2] - .003)), 32, 5)
        mirror = pose((side * 1.06, -.125, .88), 0, side * 24)
        b.pod((.17, .095), mirror, depth=.075, body=PAINT, ring=CARBON, glow=BLACK, floor=MIRROR, rim=.012, radius=.03)
        b.tube([(side * .90, -.215, .90), (side * .98, -.185, .905), (side * 1.02, -.160, .92)], .013, CARBON, height=.009)


def frame(b):
    for side in (-1, 1):
        path = spline([(.842, -.215, 1.13), (.800, .015, .975), (.738, .215, .775), (.668, .355, .575), (.628, .405, .39), (.610, .418, .05), (.610, .405, -.64)], 6)
        path = [(side * x, y, z) for x, y, z in path]
        b.tube(path, .031, LEATHER, height=.026, sides=14)
        b.tube([(x - side * .030, y - .004, z - .010) for x, y, z in path[1:20]], .0042, METAL, sides=6)
        b.tube([(x - side * .024, y - .010, z - .020) for x, y, z in path[1:17]], .0028, CYAN, sides=6)
        b.grid([[(side * lerp(.815, .612, t), lerp(-.17, .42, t), z) for t in (0, .25, .5, .75, 1)] for z in (-.26, -.40, -.52, -.64)], LEATHER, (0, 0, .2))
        b.tube([(side * lerp(.812, .612, t), lerp(-.17, .42, t), -.26) for t in (0, .25, .5, .75, 1)], .024, LEATHER, sides=10)
    header = [(x, .352 + .034 * (1 - (x / .67) ** 2), .582 + .045 * (1 - (x / .67) ** 2)) for x in stations(.67, 25)]
    b.tube(header, .030, LEATHER, height=.022, sides=14)
    b.tube([(x, y - .021, z - .018) for x, y, z in header[2:-2]], .0028, CYAN, sides=6)
    b.grid([[(x, lerp(.372, .428, smoothstep(.62, .30, z)) + .020 * (1 - (x / .64) ** 2), z) for x in stations(.64, 13)]
            for z in (.60, .5, .4, .25, 0, -.3, -.64)], SUEDE)
    b.grid([[(x, y, -.64) for x in stations(.90, 9)] for y in (-1.17, -.7, -.2, .2, .46)], LEATHER)
    b.grid([[(x, -1.15, z) for x in stations(.90, 13)] for z in (-.65, -.3, 0, .3, .6, .9, 1.08)], SUEDE)
    mirror = pose((0, .262, .60), -12)
    b.pod((.205, .046), mirror, depth=.026, body=GUNMETAL, ring=CARBON, glow=BLACK, floor=MIRROR, rim=.011, radius=.022)
    b.tube([(0, .285, .625), (0, .335, .632), (0, .37, .625)], .008, GUNMETAL, sides=8)


def seat(b):
    line = spline([(-1.12, .20), (-.80, .205), (-.695, .175), (-.672, .08), (-.692, -.10), (-.660, -.225), (-.52, -.275), (-.25, -.305), (0, -.325), (.12, -.335)], 4)
    xs = stations(.27, 25)
    rows = []
    for i, (y, z) in enumerate(line):
        a, c = Vector(line[max(0, i - 1)]), Vector(line[min(len(line) - 1, i + 1)])
        d = (c - a).normalized()
        out = Vector((-d.y, d.x)) if -d.y > 0 or d.x > 0 else Vector((d.y, -d.x))
        out = Vector((abs(d[1]), abs(d[0])))
        narrow = lerp(1, .62, smoothstep(-.15, .1, y) if z < -.2 else 0)
        row = []
        for x in xs:
            w = abs(x) / .27
            lift = .060 * smoothstep(.55, .86, w) - .11 * smoothstep(.90, 1, w) - .006 * (abs(math.sin(i * math.pi / 2)) if w < .5 else 0)
            row.append((x * narrow, y + out[0] * lift, z + out[1] * lift))
        rows.append(row)
    b.grid(rows, lambda r, c: LEATHER if abs((xs[c] + xs[c + 1]) / 2) > .155 else SUEDE)
    for side in (-1, 1):
        b.tube([(side * .152, y + .004, z + .003) for y, z in line[6:30]], .0028, AMBER, sides=5)
    b.pod((.17, .10), pose((0, .055, -.300), 0, 180), depth=.05, body=LEATHER, ring=LEATHER, floor=SUEDE, glow=AMBER, rim=.022, radius=.03)


def consoles(b):
    for side in (-1, 1):
        x0 = side * .455
        spine = spline([(-.405, .885), (-.445, .775), (-.505, .655), (-.552, .50), (-.566, .30), (-.560, .0), (-.545, -.40), (-.545, -.63)], 4)
        rings = [[(x0 + dx, top + dy if dy > -.5 else -1.16, z) for dx, dy in
                  ((.112, -1), (.112, -.040), (.104, -.014), (.086, -.002), (.045, .002), (-.045, .002), (-.086, -.002), (-.104, -.014), (-.112, -.040), (-.112, -1))]
                 for top, z in spine]
        b.loft(rings, lambda r, i: CARBON if 3 <= i <= 5 else LEATHER)
        for edge in (-.088, .088):
            b.tube([(x0 + edge, top + .001, z) for top, z in spine[2:-1]], .0035, METAL, sides=6)
        b.tube([(x0 - side * .108, top - .030, z) for top, z in spine[2:-1]], .0026, CYAN, sides=5)
        b.slab((.15, .22, .034), SUEDE, pose((x0, -.545, -.22), 90), .03, .012)
        up = lambda z, y=-.560: pose((x0, y, z), 90)
        if side > 0:
            b.lathe([(.046, .008), (.046, -.004), (.040, -.010), (.020, -.040), (.012, -.050), (0, -.050)], [METAL, METAL, LEATHER, LEATHER, METAL], up(.31))
            b.tube([(x0, -.60, .31), (x0, -.485, .318)], .0075, METAL, sides=10)
            b.lathe([(0, .026), (.014, .024), (.025, .010), (.027, -.006), (.020, -.022), (.012, -.026), (0, -.026)],
                    [METAL, LEATHER, LEATHER, LEATHER, CARBON, AMBER], pose((x0, -.468, .319), 86))
        else:
            b.lathe([(.040, .008), (.040, -.006), (.035, -.010), (.032, -.006), (.030, -.022), (.026, -.026), (0, -.026)],
                    [METAL, METAL, CYAN, GUNMETAL, METAL, GUNMETAL], up(.31))
            b.slab((.004, .018, .003), AMBER, lambda v: up(.31)((v[0], v[1] + .014, v[2] - .027)), .0015, .001)
        for n in range(3):
            place = pose((x0 + (n - 1) * .046, -.524, .592), 52)
            b.slab((.034, .030, .010), GUNMETAL, place, .005, .003)
            b.slab((.018, .004, .003), (RED if side < 0 else AMBER) if n == 1 else CYAN, lambda v, q=place: q((v[0], v[1] + .007, v[2] - .006)), .001, .001)
    for x, w in ((-.13, .07), (0, .08), (.13, .055)):
        pedal = pose((x, -.93, .90), 28)
        b.slab((w, .15, .014), METAL, pedal, .012, .004)
        for n in range(4):
            b.slab((w * .74, .010, .008), BLACK, lambda v, dy=-.048 + n * .032: pedal((v[0], v[1] + dy, v[2] - .008)), .003, .002)


# ------------------------------------------------------------------ wheel
def wheel(b):
    R = .190

    def tube(a):
        grip = max(math.exp(-((abs(math.degrees(math.pi - abs(a - math.pi))) - 88) / 30) ** 2), 0)
        return .0150 + .0032 * grip

    def rim_zone(r, i):
        a = abs(((r + .5) / 120 * 360 + 180) % 360 - 180)
        return AMBER if a < 4.2 else CARBON if a < 52 or a > 132 else SUEDE
    b.torus(R, tube, rim_zone, segments=120, sides=14, squash=1.12)
    for degrees in (-132, -52, -5.4, 5.4, 52, 132):
        a = math.radians(degrees)
        across = Vector((math.sin(a), math.cos(a), 0))
        along = Vector((math.cos(a), -math.sin(a), 0))
        t = tube(a % math.tau) + .0008
        rings = [[across * (R + math.cos(k * math.tau / 14) * s) + along * w + Vector((0, 0, math.sin(k * math.tau / 14) * s * 1.12)) for k in range(14)]
                 for w, s in ((-.0028, t - .002), (-.0020, t), (.0020, t), (.0028, t - .002))]
        b.loft(rings, METAL)
    for sign in (-1, 1):
        for i in range(26):
            a = sign * math.radians(lerp(56, 128, i / 25))
            c = Vector((math.sin(a), math.cos(a), 0)) * (R - tube(a % math.tau) * .80)
            d = Vector((math.cos(a), -math.sin(a), 0)) * .0022
            b.tube([c - d + Vector((0, 0, -.0112)), c + d + Vector((0, 0, -.0098))], .0009, AMBER, sides=4)
    for degrees in (102, -102, 180):
        a = math.radians(degrees)
        across, along = Vector((math.sin(a), math.cos(a), 0)), Vector((math.cos(a), -math.sin(a), 0))
        for scale, lift, zone, start, end in ((1, 0, METAL, .036, .180), (.56, -.0045, CARBON, .062, .158)):
            rings = []
            for i in range(15):
                s = i / 14
                r = lerp(start, end, s)
                q = (r - .036) / .144
                half = (.034 - .019 * smoothstep(0, .55, q) + .010 * smoothstep(.72, 1, q)) * scale
                depth = -.016 * (1 - smoothstep(.15, .95, q)) + lift
                thick = .0065
                rings.append([across * r + along * u * half + Vector((0, 0, depth + v * thick)) for u, v in
                              ((1, .5), (1, -.4), (.86, -1), (.4, -1.15), (-.4, -1.15), (-.86, -1), (-1, -.4), (-1, .5), (-.8, 1), (.8, 1))])
            b.loft(rings, zone)
    b.lathe([(0, .030), (.046, .030), (.053, .010), (.0545, -.010), (.050, -.024), (.040, -.031), (.020, -.0345), (0, -.035)],
            [GUNMETAL, GUNMETAL, LEATHER, LEATHER, LEATHER, LEATHER, LEATHER], sides=40)
    b.torus(.0505, .0022, METAL, pose((0, 0, -.0235)), 48, 6)
    b.torus(.0235, .0016, METAL, pose((0, 0, -.0345)), 40, 6)
    b.lathe([(.0225, -.030), (.0225, -.0352), (0, -.0356)], [BLACK, BLACK], sides=32)
    for sign in (-1, 1):
        b.slab((.0045, .024, .002), AMBER, pose((sign * .0058, -.001, -.0364), 0, 0, -sign * 24), .001, .0006)
        for x, y, zone in ((.074, .006, CYAN), (.074, -.030, WHITE), (.099, .001, RED if sign < 0 else AMBER), (.099, -.034, CYAN)):
            place = pose((sign * x, y, -.0225 + (x - .06) * .17))
            b.lathe([(.0080, .012), (.0080, -.002), (.0068, -.0034), (.0056, -.0024), (.0050, -.0046), (0, -.0050)],
                    [METAL, METAL, BLACK, zone, zone], place, 18)
        b.slab((.052, .088, .006), CARBON, pose((sign * .150, -.012, .034), 0, sign * 10, -sign * 8), .014, .002)


# ------------------------------------------------------------------ bake and export
def bake(body, occluders):
    tree = BVHTree.FromPolygons(occluders.verts, occluders.faces)
    normals = [Vector() for _ in body.verts]
    glow = []
    for face, zone in zip(body.faces, body.zones):
        a, b, c = (body.verts[i] for i in face[:3])
        n = (b - a).cross(c - a)
        for i in face:
            normals[i] += n
        if zone == CYAN:
            glow.append(sum((body.verts[i] for i in face), Vector()) / len(face))
    lights = kdtree.KDTree(max(1, len(glow)))
    for i, at in enumerate(glow):
        lights.insert(at, i)
    lights.balance()
    rng = random.Random(38)
    rays = []
    while len(rays) < 28:
        v = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)))
        if .1 < v.length < 1:
            rays.append(v.normalized())
    out = []
    for at, n in zip(body.verts, normals):
        n = n.normalized() if n.length > 0 else Vector((0, 1, 0))
        seen = 0
        for ray in rays:
            d = (ray + n * 1.05).normalized()
            hit = tree.ray_cast(at + n * .0012, d, .20)
            seen += 1 if hit[0] is None else min(1, hit[3] / .20) ** .7
        spill = 0
        if glow:
            near, _, distance = lights.find(at)
            way = (near - at).normalized() if distance > 1e-5 else n
            spill = math.exp(-distance / .035) * max(0, .35 + .65 * way.dot(n))
        out.append((seen / len(rays), min(1, spill)))
    return out


def export_object(body, occluders):
    shade = bake(body, occluders)
    mesh = bpy.data.meshes.new(body.name)
    # Unity (x, y, z) is Blender (x, z, y); the swap mirrors the winding, so reverse it here.
    mesh.from_pydata([(v.x, v.z, v.y) for v in body.verts], [], [list(reversed(f)) for f in body.faces])
    mesh.update()
    colour = mesh.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    uv = mesh.uv_layers.new(name="UVMap")
    for poly, zone in zip(mesh.polygons, body.zones):
        poly.use_smooth = True
        n = poly.normal
        axis = max(range(3), key=lambda i: abs(n[i]))
        for li in poly.loop_indices:
            index = mesh.loops[li].vertex_index
            ao, spill = shade[index]
            colour.data[li].color_srgb = (ao, zone / 15, spill, 1)
            q = mesh.vertices[index].co
            uv.data[li].uv = (q.y, q.z) if axis == 0 else (q.x, q.z) if axis == 1 else (q.x, q.y)
    mesh.set_sharp_from_angle(angle=math.radians(36))
    obj = bpy.data.objects.new(body.name, mesh)
    bpy.context.collection.objects.link(obj)
    print("COCKPIT", body.name, "triangles", sum(len(f) - 2 for f in body.faces), "vertices", len(body.verts))
    return obj


def check_sealed(body):
    """Every sightline under the window line must end on the car, never on the road."""
    tree = BVHTree.FromPolygons(body.verts, body.faces)
    leaks = []
    seat = (0, -.052, .064)  # RaceLegendsCockpitBuilder.SeatForward, seen from the cabin
    for lean in ((0, 0, 0), (-.12, .03, .05), (.12, .03, .05), (0, -.08, .10), (0, .06, -.05), (0, 0, .08), (0, 0, .16)):
        eye = tuple(a + b for a, b in zip(seat, lean))
        for yaw in range(-180, 180, 3):
            for pitch in range(-88, -15, 3):
                y, q = math.radians(yaw + .13), math.radians(pitch - .21)
                d = Vector((math.sin(y) * math.cos(q), math.sin(q), math.cos(y) * math.cos(q)))
                at = Vector(eye)
                while True:
                    hit = tree.ray_cast(at, d, 5)
                    if hit[0] is None or hit[1].dot(d) < 0:
                        break
                    at = hit[0] + d * 1e-4  # back faces are culled, so look through them
                if hit[0] is None:
                    leaks.append((eye, yaw, pitch))
    print("COCKPIT leaks", len(leaks), leaks[:12])
    return leaks


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cabin, rim = Body("Cockpit_body"), Body("Steering_wheel")
    for part in (dashboard, bonnet, doors, frame, seat, consoles):
        part(cabin)
    wheel(rim)
    leaks = check_sealed(cabin)
    objects = [export_object(cabin, cabin), export_object(rim, rim)]
    for obj in objects:
        obj.select_set(True)
    output = os.path.abspath(OUTPUT)
    os.makedirs(os.path.dirname(output), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=output, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="OFF", use_triangles=True, colors_type="SRGB",
                             add_leaf_bones=False, bake_anim=False, bake_space_transform=True)
    if leaks:
        raise SystemExit("The cabin is not sealed below the window line")


if __name__ == "__main__":
    build()
