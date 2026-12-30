using System;
using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    /// <summary>
    /// Six-lane airfield runway for the drag races. The player car stays at Unity z = 8 and the strip,
    /// rival, oncoming cars and turbos scroll past using runway distances from the simulation.
    /// </summary>
    public sealed class DragStripView
    {
        public const float Near = -60, Far = 520, DashSpacing = 14, LightSpacing = 30, SceneryLoop = 720;
        private const int DashRows = 42, LightRows = 20, OncomingPool = 8, TurboPool = 10, Hangars = 6, Planes = 3;
        private readonly Transform root, rival, finish, startLine;
        private readonly List<Transform> dashes = new List<Transform>(), lights = new List<Transform>(), stripes = new List<Transform>();
        private readonly List<Transform> oncoming = new List<Transform>(), turbos = new List<Transform>(), scenery = new List<Transform>();
        private readonly List<float> sceneryAt = new List<float>();

        public bool Visible { get; private set; }
        public Transform Rival => rival;
        public IReadOnlyList<Transform> Oncoming => oncoming;
        public IReadOnlyList<Transform> Turbos => turbos;

        public DragStripView(Transform parent, Func<string, Color, bool, Material> mat, Action<Transform, int> car, Material turboIcon)
        {
            root = new GameObject("Airfield drag strip").transform; root.SetParent(parent, false);
            var half = RaceSimulation.DragHalfWidth;
            var length = Far - Near; var middle = (Far + Near) * .5f;
            ArcadeArt.Shape(root, "Airfield grass", PrimitiveType.Cube, mat("airfieldgrass", ArcadeArt.ColorFrom("#5C7A45"), false), new Vector3(0, -.32f, middle), new Vector3(1400, .2f, length + 400));
            ArcadeArt.Shape(root, "Runway", PrimitiveType.Cube, mat("runway", ArcadeArt.ColorFrom("#2C3036"), false), new Vector3(0, -.1f, middle), new Vector3(half * 2 + 8, .2f, length));
            ArcadeArt.Shape(root, "Taxiway", PrimitiveType.Cube, mat("taxiway", ArcadeArt.ColorFrom("#3A3F45"), false), new Vector3(-half - 30, -.15f, middle), new Vector3(14, .2f, length));
            for (var side = -1; side <= 1; side += 2)
            {
                ArcadeArt.Shape(root, "Edge line", PrimitiveType.Cube, mat("marking", ArcadeArt.White, true), new Vector3(side * (half - .3f), .02f, middle), new Vector3(.25f, .04f, length));
                ArcadeArt.Shape(root, "Crash barrier", PrimitiveType.Cube, mat("barrier", ArcadeArt.ColorFrom("#C9CED3"), false), new Vector3(side * (half + .35f), .45f, middle), new Vector3(.5f, .9f, length));
            }
            for (var row = 0; row < DashRows; row++)
                for (var lane = 1; lane < 6; lane++)
                {
                    var dash = ArcadeArt.Shape(root, "Lane dash", PrimitiveType.Cube, mat("marking", ArcadeArt.White, true), Vector3.zero, new Vector3(.18f, .04f, 4.5f)).transform;
                    dash.localPosition = new Vector3(-half + lane * RaceSimulation.DragLaneWidth, .02f, 0);
                    dashes.Add(dash);
                }
            var lamp = mat("runwaylight", ArcadeArt.ColorFrom("#FFE08A"), true);
            var stripeRed = mat("barrierred", ArcadeArt.ColorFrom("#E8343A"), false);
            for (var row = 0; row < LightRows; row++)
                for (var side = -1; side <= 1; side += 2)
                {
                    lights.Add(ArcadeArt.Shape(root, "Runway light", PrimitiveType.Cube, lamp, new Vector3(side * (half + 1.4f), .25f, 0), new Vector3(.3f, .3f, .3f)).transform);
                    stripes.Add(ArcadeArt.Shape(root, "Barrier stripe", PrimitiveType.Cube, stripeRed, new Vector3(side * (half + .35f), .46f, 0), new Vector3(.54f, .92f, 5)).transform);
                }
            startLine = ArcadeArt.Shape(root, "Start line", PrimitiveType.Cube, mat("marking", ArcadeArt.White, true), Vector3.zero, new Vector3(half * 2, .05f, .8f)).transform;
            finish = BuildFinish(mat, half);
            BuildScenery(mat);
            rival = new GameObject("Drag rival").transform; rival.SetParent(root, false); car(rival, 0);
            for (var i = 0; i < OncomingPool; i++)
            {
                var t = new GameObject("Drag oncoming " + i).transform; t.SetParent(root, false); car(t, i + 1);
                // Oncoming headlights shine back down the runway towards the player.
                for (var side = -1; side <= 1; side += 2)
                    ArcadeArt.Shape(t, "Oncoming headlight", PrimitiveType.Cube, mat("oncominglight", ArcadeArt.ColorFrom("#FFF6D6"), true), new Vector3(side * .62f, .62f, 2.15f), new Vector3(.34f, .16f, .08f));
                oncoming.Add(t);
            }
            for (var i = 0; i < TurboPool; i++)
            {
                var t = new GameObject("Drag turbo " + i).transform; t.SetParent(root, false);
                ArcadeArt.Shape(t, "Turbo icon", PrimitiveType.Quad, turboIcon, Vector3.zero, Vector3.one * 1.8f);
                ArcadeArt.Shape(t, "Turbo pad", PrimitiveType.Cube, mat("turbopad", ArcadeArt.ColorFrom("#33E8FF"), true), new Vector3(0, -1.45f, 0), new Vector3(2.6f, .05f, 2.6f));
                turbos.Add(t);
            }
            root.gameObject.SetActive(false);
        }

        private Transform BuildFinish(Func<string, Color, bool, Material> mat, float half)
        {
            var gantry = new GameObject("Finish gantry").transform; gantry.SetParent(root, false);
            var steel = mat("gantry", ArcadeArt.ColorFrom("#D7DEE5"), false);
            for (var side = -1; side <= 1; side += 2)
                ArcadeArt.Shape(gantry, "Finish post", PrimitiveType.Cube, steel, new Vector3(side * (half + 1.2f), 4, 0), new Vector3(.6f, 8, .6f));
            var black = mat("chequerblack", ArcadeArt.ColorFrom("#111111"), false); var white = mat("marking", ArcadeArt.White, true);
            const int squares = 16;
            var size = (half * 2 + 3) / squares;
            for (var i = 0; i < squares; i++)
                for (var row = 0; row < 2; row++)
                    ArcadeArt.Shape(gantry, "Finish chequer", PrimitiveType.Cube, (i + row) % 2 == 0 ? black : white, new Vector3(-half - 1.5f + (i + .5f) * size, 7.2f + row * size, 0), new Vector3(size, size, .2f));
            for (var i = 0; i < squares; i++)
                ArcadeArt.Shape(gantry, "Finish line", PrimitiveType.Cube, i % 2 == 0 ? black : white, new Vector3(-half + (i + .5f) * half * 2 / squares, .03f, 0), new Vector3(half * 2 / squares, .05f, 1.2f));
            return gantry;
        }

        private void BuildScenery(Func<string, Color, bool, Material> mat)
        {
            var hangarWall = mat("hangar", ArcadeArt.ColorFrom("#8D99A6"), false);
            var hangarRoof = mat("hangarroof", ArcadeArt.ColorFrom("#5E6B78"), false);
            var door = mat("hangardoor", ArcadeArt.ColorFrom("#39424C"), false);
            for (var i = 0; i < Hangars; i++)
            {
                var side = i % 2 == 0 ? -1 : 1;
                var t = new GameObject("Hangar").transform; t.SetParent(root, false);
                ArcadeArt.Shape(t, "Hangar body", PrimitiveType.Cube, hangarWall, new Vector3(0, 6, 0), new Vector3(26, 12, 34));
                var roof = ArcadeArt.Shape(t, "Hangar roof", PrimitiveType.Cylinder, hangarRoof, new Vector3(0, 12, 0), new Vector3(26, 17, 6)).transform;
                roof.localRotation = Quaternion.Euler(90, 0, 0);
                ArcadeArt.Shape(t, "Hangar door", PrimitiveType.Cube, door, new Vector3(-side * 13.05f, 5, 0), new Vector3(.2f, 9, 24));
                t.localPosition = new Vector3(side * 52, 0, 0);
                scenery.Add(t); sceneryAt.Add(i * SceneryLoop / Hangars);
            }
            var tower = new GameObject("Control tower").transform; tower.SetParent(root, false);
            ArcadeArt.Shape(tower, "Tower shaft", PrimitiveType.Cylinder, hangarWall, new Vector3(0, 11, 0), new Vector3(5, 11, 5));
            ArcadeArt.Shape(tower, "Tower cab", PrimitiveType.Cylinder, mat("towerglass", ArcadeArt.ColorFrom("#7FD6F2"), true), new Vector3(0, 24, 0), new Vector3(9, 2.2f, 9));
            ArcadeArt.Shape(tower, "Tower roof", PrimitiveType.Cylinder, hangarRoof, new Vector3(0, 26.6f, 0), new Vector3(10, .4f, 10));
            ArcadeArt.Shape(tower, "Tower beacon", PrimitiveType.Sphere, mat("beacon", ArcadeArt.ColorFrom("#FF4B3A"), true), new Vector3(0, 27.6f, 0), Vector3.one * 1.1f);
            tower.localPosition = new Vector3(70, 0, 0);
            scenery.Add(tower); sceneryAt.Add(SceneryLoop * .5f + 40);
            var body = mat("planebody", ArcadeArt.ColorFrom("#E9EEF2"), false);
            var trim = mat("planetrim", ArcadeArt.ColorFrom("#2F6FD0"), false);
            for (var i = 0; i < Planes; i++)
            {
                var t = new GameObject("Parked plane").transform; t.SetParent(root, false);
                var fuselage = ArcadeArt.Shape(t, "Fuselage", PrimitiveType.Cylinder, body, new Vector3(0, 2.4f, 0), new Vector3(2.6f, 9, 2.6f)).transform;
                fuselage.localRotation = Quaternion.Euler(90, 0, 0);
                ArcadeArt.Shape(t, "Wing", PrimitiveType.Cube, body, new Vector3(0, 2.2f, .5f), new Vector3(22, .35f, 3.2f));
                ArcadeArt.Shape(t, "Tailplane", PrimitiveType.Cube, body, new Vector3(0, 2.8f, -7.6f), new Vector3(8, .25f, 1.6f));
                ArcadeArt.Shape(t, "Fin", PrimitiveType.Cube, trim, new Vector3(0, 4.9f, -7.8f), new Vector3(.3f, 4.2f, 2.2f));
                ArcadeArt.Shape(t, "Stripe", PrimitiveType.Cube, trim, new Vector3(0, 2.4f, 0), new Vector3(2.66f, .4f, 16));
                t.localPosition = new Vector3(-RaceSimulation.DragHalfWidth - 30, 0, 0);
                t.localRotation = Quaternion.Euler(0, i % 2 == 0 ? 90 : -90, 0);
                scenery.Add(t); sceneryAt.Add(SceneryLoop * (i + .3f) / Planes);
            }
        }

        public static float UnityZ(float at, float distance) => MiniGameViews.CarZ + at - distance;
        private static bool InView(float z) => z > Near && z < Far;

        public void Hide()
        {
            if (!Visible) return;
            Visible = false; root.gameObject.SetActive(false);
        }

        /// <summary>Returns true while the drag strip replaces the road view.</summary>
        public bool Render(RaceSimulation race)
        {
            if (!race.Drag || race.State == RaceState.Ready) { Hide(); return false; }
            if (!Visible) { Visible = true; root.gameObject.SetActive(true); }
            var distance = race.Distance;
            var dashPhase = Mathf.Repeat(distance, DashSpacing);
            for (var row = 0; row < DashRows; row++)
            {
                var z = Near + row * DashSpacing - dashPhase;
                for (var lane = 0; lane < 5; lane++)
                {
                    var dash = dashes[row * 5 + lane];
                    dash.localPosition = new Vector3(dash.localPosition.x, .02f, z);
                }
            }
            var lightPhase = Mathf.Repeat(distance, LightSpacing);
            for (var i = 0; i < lights.Count; i++)
            {
                var z = Near + (i / 2) * LightSpacing - lightPhase;
                lights[i].localPosition = new Vector3(lights[i].localPosition.x, .25f, z);
                stripes[i].localPosition = new Vector3(stripes[i].localPosition.x, .46f, z + LightSpacing * .5f);
            }
            for (var i = 0; i < scenery.Count; i++)
            {
                var z = Near + Mathf.Repeat(sceneryAt[i] - distance, SceneryLoop);
                scenery[i].localPosition = new Vector3(scenery[i].localPosition.x, 0, z);
                scenery[i].gameObject.SetActive(z < Far + 150);
            }
            Place(startLine, UnityZ(0, distance), .03f);
            Place(finish, UnityZ(RaceSimulation.DragLength, distance), 0);
            var rivalZ = UnityZ(race.RivalDistance, distance);
            Place(rival, rivalZ, 0, RaceSimulation.DragRivalLane);
            var used = 0;
            foreach (var c in race.DragCars)
            {
                if (!c.Active || used >= oncoming.Count) continue;
                var z = UnityZ(c.At, distance);
                if (!InView(z)) continue;
                var t = oncoming[used++];
                t.gameObject.SetActive(true);
                t.localPosition = new Vector3(c.X, 0, z);
                t.localRotation = Quaternion.Euler(0, 180, 0);
            }
            for (var i = used; i < oncoming.Count; i++) oncoming[i].gameObject.SetActive(false);
            used = 0;
            foreach (var p in race.Pickups)
            {
                if (!p.Active || used >= turbos.Count) continue;
                var z = UnityZ(p.At, distance);
                if (!InView(z)) continue;
                var t = turbos[used++];
                t.gameObject.SetActive(true);
                t.localPosition = new Vector3(p.Lane, 1.5f + .15f * Mathf.Sin(race.VisualTime * 3 + p.At * .01f), z);
            }
            for (var i = used; i < turbos.Count; i++) turbos[i].gameObject.SetActive(false);
            return true;
        }

        private static void Place(Transform t, float z, float y, float x = 0)
        {
            var show = InView(z);
            t.gameObject.SetActive(show);
            if (show) t.localPosition = new Vector3(x, y, z);
        }
    }
}
