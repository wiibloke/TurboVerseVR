using System;
using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    /// <summary>
    /// Renders the Tunnel Breaker concrete tunnel and the Space Battle arena from the simulation state.
    /// Simulation z grows toward the player; Unity z grows away from the camera, so positions
    /// are mirrored around the shared car position (Unity z = 8).
    /// </summary>
    public sealed class MiniGameViews : MonoBehaviour
    {
        public const float CarZ = 8;
        private const int StarCount = 220, TunnelSegments = 15, DashRows = 28;
        private const float SegmentLength = 10;

        private Transform breakerRoot, spaceRoot, funnel, portal, hyperspace, spaceHeadlights;
        private readonly List<Transform> breakerCars = new List<Transform>();
        private readonly List<Transform> breakerShots = new List<Transform>();
        private readonly List<Transform> dashes = new List<Transform>();
        private readonly List<Transform> cavern = new List<Transform>(), tunnelFans = new List<Transform>();
        private readonly List<GameObject> vaults = new List<GameObject>();
        private readonly List<Transform> stars = new List<Transform>();
        private readonly List<Transform> spaceEnemies = new List<Transform>();
        private readonly List<Transform> bullets = new List<Transform>();
        private readonly List<Transform> enemyShots = new List<Transform>();
        private readonly List<Transform> spacePickups = new List<Transform>();
        private Material portalMaterial, funnelSurface;
        private Func<string, Color, bool, Material> mat;

        public bool BreakerVisible { get; private set; }
        public bool SpaceVisible { get; private set; }
        public bool MazeVisible { get; private set; }
        private MazeIslandView maze;

        public static float ToUnityZ(float simZ, float playerZ) => CarZ + (playerZ - simZ);

        public void Build(Func<string, Color, bool, Material> material, Action<Transform, int> rival, Material fireIcon)
        {
            mat = material;
            BuildBreaker(rival);
            BuildSpace(rival,fireIcon);
            maze=new MazeIslandView(transform,mat);
            var library=RLVisuals.Library;
            if(library!=null)
            {
                RLVisuals.Detail(mat("breakerroad",ArcadeArt.ColorFrom("#1E2A36"),false),library.Asphalt,.65f);
                RLVisuals.Detail(mat("cavernfloor",ArcadeArt.ColorFrom("#203447"),false),library.Rock,.65f);
                RLVisuals.Detail(mat("cavernrock",ArcadeArt.ColorFrom("#3E6680"),false),library.Rock,.7f);
            }
            Hide();
        }

        private void BuildBreaker(Action<Transform, int> rival)
        {
            breakerRoot = new GameObject("Tunnel Breaker arena").transform; breakerRoot.SetParent(transform, false);
            ArcadeArt.Shape(breakerRoot, "Six lane road", PrimitiveType.Cube, mat("breakerroad", ArcadeArt.ColorFrom("#1E2A36"), false), new Vector3(0, -.1f, 60), new Vector3(TunnelBreaker.Wall * 2, .2f, TunnelBreaker.RoadLength));
            ArcadeArt.Shape(breakerRoot, "Cavern floor", PrimitiveType.Cube, mat("cavernfloor", ArcadeArt.ColorFrom("#203447"), false), new Vector3(0, -.35f, 90), new Vector3(220, .2f, 260));
            for (var side = -1; side <= 1; side += 2)
                ArcadeArt.Shape(breakerRoot, "Road edge", PrimitiveType.Cube, mat("breakeredge", ArcadeArt.ColorFrom("#5CFF8A"), true), new Vector3(side * TunnelBreaker.Wall, .02f, 60), new Vector3(.18f, .08f, TunnelBreaker.RoadLength));
            for (var row = 0; row < DashRows; row++)
                for (var lane = 1; lane < 6; lane++)
                {
                    var dash = ArcadeArt.Shape(breakerRoot, "Lane dash", PrimitiveType.Cube, mat("marking", ArcadeArt.White, true), Vector3.zero, new Vector3(.12f, .04f, 2.2f));
                    dash.transform.localPosition = new Vector3(-TunnelBreaker.Wall + lane * 4, .02f, 0);
                    dashes.Add(dash.transform);
                }
            // A cast-concrete road tunnel: plinth walls, an elliptical vault and pairs of jet fans under the crown.
            var concrete = TunnelKit.ConcreteMaterial();
            var metal = ArcadeArt.Material(Color.white);
            var strip = mat("tunnelstrip", ArcadeArt.ColorFrom("#FFB21F"), true);
            var lower = new ArcadeMesh(); var upper = new ArcadeMesh(); var lamps = new ArcadeMesh();
            const float half = TunnelBreaker.Wall + 1, spring = 6, crown = 12, tile = TunnelKit.Tile;
            var profile = TunnelKit.Profile(half, spring, crown, 18);
            var rib = Color.Lerp(TunnelKit.Concrete, TunnelKit.Plinth, .3f);
            for (var j = 0; j < profile.Count - 1; j++)
            {
                var a = profile[j]; var b = profile[j + 1];
                var top = Mathf.Max(a.up, b.up);
                var tint = top <= 1.01f && Mathf.Approximately(a.across, b.across) ? TunnelKit.Plinth : TunnelKit.Concrete;
                var target = top <= spring + 2.5f ? lower : upper;
                target.Panel(new Vector3(a.across, a.up, 0), new Vector3(a.across, a.up, SegmentLength), new Vector3(b.across, b.up, SegmentLength), new Vector3(b.across, b.up, 0), tint,
                    new Vector2(a.arc / tile, 0), new Vector2(a.arc / tile, SegmentLength / tile), new Vector2(b.arc / tile, SegmentLength / tile), new Vector2(b.arc / tile, 0));
                target.Panel(new Vector3(a.across * .995f, a.up - .01f, 0), new Vector3(a.across * .995f, a.up - .01f, .6f), new Vector3(b.across * .995f, b.up - .01f, .6f), new Vector3(b.across * .995f, b.up - .01f, 0), rib,
                    new Vector2(a.arc / tile, 0), new Vector2(a.arc / tile, .15f), new Vector2(b.arc / tile, .15f), new Vector2(b.arc / tile, 0));
            }
            for (var side = -1; side <= 1; side += 2)
            {
                var x = side * (half - .04f);
                // Wind each strip to face into the tunnel; the glow material culls back faces.
                void Strip(float bottom, float top, float from, float to)
                {
                    var near = side < 0 ? from : to; var far = side < 0 ? to : from;
                    lamps.Panel(new Vector3(x, bottom, near), new Vector3(x, bottom, far), new Vector3(x, top, far), new Vector3(x, top, near), Color.white);
                }
                Strip(1.3f, 1.48f, 0, SegmentLength);
                Strip(spring - .2f, spring + .1f, 1, 3);
            }
            var wallMesh = lower.Bake("Tunnel walls"); var vaultMesh = upper.Bake("Tunnel vault"); var lampMesh = lamps.Bake("Tunnel lamps");
            for (var i = 0; i < TunnelSegments; i++)
            {
                var segment = new GameObject("Tunnel segment").transform; segment.SetParent(breakerRoot, false);
                ArcadeMesh.Attach(segment, "Concrete walls", wallMesh, concrete);
                ArcadeMesh.Attach(segment, "Wall lamps", lampMesh, strip);
                var vault = new GameObject("Vault").transform; vault.SetParent(segment, false);
                ArcadeMesh.Attach(vault, "Concrete vault", vaultMesh, concrete);
                if (i % 2 == 0)
                    for (var side = -1; side <= 1; side += 2)
                    {
                        const float across = 6.5f;
                        var lift = spring + (crown - spring) * Mathf.Sqrt(1 - across * across / (half * half));
                        tunnelFans.Add(TunnelKit.Fan(vault, metal, new Vector3(side * across, lift - 1.25f, SegmentLength * .5f), Quaternion.identity, 1.2f));
                    }
                vaults.Add(vault.gameObject);
                cavern.Add(segment);
            }
            funnel = new GameObject("Capture funnel").transform; funnel.SetParent(breakerRoot, false);
            var surfaceColor = ArcadeArt.ColorFrom("#31FFCF"); surfaceColor.a = .24f;
            funnelSurface = ArcadeArt.Material(surfaceColor, true, true);
            AddMesh(funnel, "Funnel surface", FunnelMesh(false), funnelSurface);
            AddMesh(funnel, "Funnel lines", FunnelMesh(true), mat("funnel", ArcadeArt.ColorFrom("#8BFFF0"), true));
            for (var i = 0; i < TunnelBreaker.Columns; i++)
            {
                var car = new GameObject("Breaker car").transform; car.SetParent(breakerRoot, false); rival(car, i % 3); breakerCars.Add(car);
            }
            for (var i = 0; i < TunnelBreaker.ShotLimit; i++)
                breakerShots.Add(ArcadeArt.Shape(breakerRoot, "Breaker shot", PrimitiveType.Sphere, mat("breakershot", ArcadeArt.ColorFrom("#FF4A6A"), true), Vector3.zero, new Vector3(.44f, .44f, .8f)).transform);
            portal = new GameObject("Breaker portal", typeof(MeshFilter), typeof(MeshRenderer)).transform; portal.SetParent(transform, false);
            portal.GetComponent<MeshFilter>().sharedMesh = ArcadeArt.RingMesh(9, 7.8f, 64);
            portalMaterial = ArcadeArt.Material(ArcadeArt.Cyan, true, true);
            portal.GetComponent<MeshRenderer>().sharedMaterial = portalMaterial;
        }

        private static readonly float[] FunnelRadii = { 4, 3, 1.6f, .6f }, FunnelDepths = { 8, 5, 2, 0 }, FunnelHeights = { .18f, .35f, .65f, 1 };

        /// <summary>Port of the breaker.ts funnel: four elliptical rings, wide mouth ahead of the car.</summary>
        public static Mesh FunnelMesh(bool lines)
        {
            const int sides = 20;
            var vertices = new List<Vector3>();
            for (var ring = 0; ring < FunnelRadii.Length; ring++)
                for (var side = 0; side < sides; side++)
                {
                    var angle = side / (float)sides * Mathf.PI * 2;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * FunnelRadii[ring], FunnelHeights[ring], Mathf.Sin(angle) * FunnelRadii[ring] * .45f + FunnelDepths[ring]));
                }
            var indices = new List<int>();
            var mesh = new Mesh { name = lines ? "Breaker funnel lines" : "Breaker funnel" };
            mesh.SetVertices(vertices);
            if (lines)
            {
                for (var side = 0; side < sides; side++)
                {
                    for (var ring = 0; ring < FunnelRadii.Length - 1; ring++) { indices.Add(ring * sides + side); indices.Add((ring + 1) * sides + side); }
                    if (side % 2 != 0) continue;
                    foreach (var ring in new[] { 0, FunnelRadii.Length - 1 }) { indices.Add(ring * sides + side); indices.Add(ring * sides + (side + 2) % sides); }
                }
                mesh.SetIndices(indices, MeshTopology.Lines, 0);
            }
            else
            {
                for (var ring = 0; ring < FunnelRadii.Length - 1; ring++)
                    for (var side = 0; side < sides; side++)
                    {
                        var current = ring * sides + side; var next = ring * sides + (side + 1) % sides;
                        indices.AddRange(new[] { current, next, current + sides, next, next + sides, current + sides });
                    }
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddMesh(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void BuildSpace(Action<Transform, int> rival, Material fireIcon)
        {
            var streaks=new ArcadeMesh();
            var rng=new System.Random(11);
            float R()=>(float)rng.NextDouble();
            var violet=ArcadeArt.ColorFrom("#8E6BFF");
            for(int i=0;i<1100;i++)
            {
                var angle=R()*Mathf.PI*2;var radius=Mathf.Lerp(1.5f,85,R()*R());
                var z=Mathf.Lerp(18,460,R());var length=Mathf.Lerp(10,46,R())*(1+radius/25);
                var radial=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                var start=Vector3.up*3.2f+radial*radius+Vector3.forward*z;
                var pick=R();
                var color=pick<.38f?ArcadeArt.Cyan:pick<.66f?ArcadeArt.Magenta:pick<.8f?violet:ArcadeArt.White;
                var width=Mathf.Lerp(.05f,.24f,R())*(1+radius/40);
                streaks.Streak(start,start+Vector3.forward*length,new Vector3(-radial.y,radial.x,0)*width,color);
            }
            var warp=ArcadeArt.Material(Color.white,true,true);warp.SetFloat("_Fog",0);
            hyperspace=ArcadeMesh.Attach(transform,"Hyperspace",streaks.Bake("Hyperspace trails"),warp).transform;
            spaceRoot = new GameObject("Space Battle arena").transform; spaceRoot.SetParent(transform, false);
            var starMat = mat("star", ArcadeArt.White, true); var blueStar = mat("bluestar", ArcadeArt.ColorFrom("#6FD8FF"), true);
            var random = new System.Random(4);
            for (var i = 0; i < StarCount; i++)
            {
                var x = (float)(random.NextDouble() * 120 - 60); var y = (float)(random.NextDouble() * 50 - 25);
                if (Mathf.Abs(x) < 6 && Mathf.Abs(y) < 4) y += 8;
                var star = ArcadeArt.Shape(spaceRoot, "Star", PrimitiveType.Cube, i % 4 == 0 ? blueStar : starMat, new Vector3(x, y, (float)(random.NextDouble() * 220 - 20)), new Vector3(.08f, .08f, .9f));
                stars.Add(star.transform);
            }
            var beamMat = ArcadeArt.Material(new Color(.82f, .94f, 1, .22f), true, true);
            var exhaustMat = mat("spaceexhaust", ArcadeArt.ColorFrom("#FF5A3C"), true);
            for (var i = 0; i < SpaceBattle.EnemyCount; i++)
            {
                var e = new GameObject("Space raider").transform; e.SetParent(spaceRoot, false); rival(e, i % 3);
                // Beams lead the nose (+z, the way the raider is heading); only a short exhaust glow sits behind.
                for (var side = -1; side <= 1; side += 2)
                {
                    Headlight(e, beamMat, side);
                    ArcadeArt.Shape(e, "Engine glow", PrimitiveType.Cube, exhaustMat, new Vector3(side * .45f, .6f, -2.35f), new Vector3(.12f, .12f, .5f));
                }
                spaceEnemies.Add(e);
            }
            spaceHeadlights = new GameObject("Player headlights").transform; spaceHeadlights.SetParent(spaceRoot, false);
            for (var side = -1; side <= 1; side += 2) Headlight(spaceHeadlights, beamMat, side);
            for (var i = 0; i < 96; i++)
                bullets.Add(ArcadeArt.Shape(spaceRoot, "Laser", PrimitiveType.Cube, mat("shot", ArcadeArt.Cyan, true), Vector3.zero, new Vector3(.12f, .12f, 1.6f)).transform);
            for (var i = 0; i < SpaceBattle.EnemyProjectilePool; i++)
                enemyShots.Add(ArcadeArt.Shape(spaceRoot, "Enemy plasma", PrimitiveType.Sphere, mat("plasma", ArcadeArt.Magenta, true), Vector3.zero, Vector3.one * .5f).transform);
            for (var i = 0; i < 2; i++)
                spacePickups.Add(ArcadeArt.Shape(spaceRoot, "Fire pickup", PrimitiveType.Quad, fireIcon, Vector3.zero, Vector3.one).transform);
        }

        public const float HeadlightLength = 9;

        private static void Headlight(Transform parent, Material material, int side) =>
            ArcadeArt.Shape(parent, "Headlight", PrimitiveType.Cube, material, new Vector3(side * .62f, .62f, 2.1f + HeadlightLength * .5f), new Vector3(.7f, .22f, HeadlightLength));

        public void Hide()
        {
            hyperspace.gameObject.SetActive(false);
            breakerRoot.gameObject.SetActive(false); spaceRoot.gameObject.SetActive(false); portal.gameObject.SetActive(false);
            maze.Visible=false;
            BreakerVisible = SpaceVisible = MazeVisible = false;
        }

        public void Prepare(int level)
        {
            if(TrackSchedule.Maze(level))maze.Prepare(level);
        }

        /// <summary>Updates arena objects and returns true when the road scene should be hidden.</summary>
        public bool Render(RaceSimulation race, Transform car)
        {
            Hide();
            if(race.OnEntryLane)return false;
            switch (race.Phase)
            {
                case RacePhase.TunnelBreakerTravel: return RenderTravel(race, car);
                case RacePhase.TunnelBreaker: RenderBreaker(race, car); return true;
                case RacePhase.Maze: RenderMaze(race, car); return true;
                case RacePhase.SpaceLaunch:
                    SpaceVisible=true;
                    hyperspace.gameObject.SetActive(true);
                    hyperspace.localPosition=Vector3.back*(race.PhaseTime*90);
                    car.localPosition=new Vector3(0,.9f,CarZ);
                    car.localRotation=Quaternion.identity;
                    return true;
                case RacePhase.SpaceFlight:
                case RacePhase.SpaceBattle:
                case RacePhase.SpaceReturn: RenderSpace(race, car); return true;
                default: return false;
            }
        }

        private bool RenderTravel(RaceSimulation race, Transform car)
        {
            var entry = !race.BreakerReturning;
            var progress = race.BreakerTravelProgress;
            if (!entry&&TunnelBreaker.Portal(false,progress,out var z,out var opacity))
            {
                portal.gameObject.SetActive(true);
                portal.localPosition = new Vector3(car.localPosition.x, 4, ToUnityZ(z, TunnelBreaker.PlayerZ));
                var c = ArcadeArt.Cyan; c.a = opacity; portalMaterial.color = c;
                if (portalMaterial.HasProperty("_BaseColor")) portalMaterial.SetColor("_BaseColor", c);
            }
            var blend = TunnelBreaker.Transition(entry, progress).x;
            var arena = blend > .5f;
            if (arena)
            {
                if (race.Entry != null && race.Entry.Maze) RenderMaze(race, car);
                else RenderBreaker(race, car);
            }
            return arena;
        }

        private void RenderMaze(RaceSimulation race, Transform car)
        {
            maze.Render(race.Maze, car, CarZ);
            MazeVisible = maze.Visible;
        }

        private void RenderBreaker(RaceSimulation race, Transform car)
        {
            var b = race.Breaker;
            breakerRoot.gameObject.SetActive(true); BreakerVisible = true;
            var scroll = Mathf.Repeat(b.RoadScroll, TunnelBreaker.RoadDashSpacing);
            for (var i = 0; i < dashes.Count; i++)
            {
                var row = i / 5; var d = dashes[i];
                d.localPosition = new Vector3(d.localPosition.x, .02f, -10 + row * TunnelBreaker.RoadDashSpacing - scroll);
            }
            const float loop = TunnelSegments * SegmentLength;
            // The desktop camera looks straight down, so only the headset sees the vault and fans overhead.
            for (var i = 0; i < cavern.Count; i++)
            {
                cavern[i].localPosition = new Vector3(0, 0, Mathf.Repeat(i * SegmentLength - b.RoadScroll, loop) - 20);
                vaults[i].SetActive(ArcadeHud.Xr);
            }
            TunnelKit.Spin(tunnelFans, race.VisualTime);
            funnel.localPosition = new Vector3(b.PaddleX, 0, ToUnityZ(TunnelBreaker.FunnelZ, TunnelBreaker.PlayerZ));
            funnel.localScale = new Vector3(b.PaddleHalf / TunnelBreaker.PaddleHalfBase, 1, 1);
            var surface = ArcadeArt.ColorFrom("#31FFCF"); surface.a = Mathf.Clamp01(.24f + b.CollectFlash); funnelSurface.color = surface;
            for (var i = 0; i < breakerCars.Count; i++)
            {
                var c = b.Cars[i]; var view = breakerCars[i];
                var capturing = c.Collected && c.Capture > 0;
                view.gameObject.SetActive(c.Active || capturing);
                if (!c.Active && !capturing) continue;
                var progress = capturing ? 1 - c.Capture / .3f : 0;
                var simZ = c.Z + (TunnelBreaker.PlayerZ - 1.5f - c.Z) * progress;
                view.localPosition = new Vector3(c.X + (b.PaddleX - c.X) * progress, .08f + progress * .8f, ToUnityZ(simZ, TunnelBreaker.PlayerZ));
                // Three.js yaw (forward -z) converts to Unity yaw (forward +z) by negation.
                view.localRotation = Quaternion.Euler(0, -(180 - Mathf.Clamp(c.Vx * .035f, -.35f, .35f) * Mathf.Rad2Deg), -Mathf.Clamp(c.Vx * .015f, -.15f, .15f) * Mathf.Rad2Deg);
                view.localScale = Vector3.one * (.8f * (1 - progress * .75f));
            }
            for (var i = 0; i < breakerShots.Count; i++)
            {
                var s = b.Shots[i]; breakerShots[i].gameObject.SetActive(s.Active);
                if (s.Active) { breakerShots[i].localPosition = new Vector3(s.X, .8f, ToUnityZ(s.Z, TunnelBreaker.PlayerZ)); breakerShots[i].localRotation = Quaternion.Euler(0, Mathf.Atan2(s.Vx, -s.Vz) * Mathf.Rad2Deg, 0); }
            }
            car.localPosition = new Vector3(b.PaddleX, 0, CarZ);
            car.localRotation = Quaternion.Euler(0, 0, b.HitFlash > 0 ? Mathf.Sin(b.HitFlash * 40) * 6 : 0);
        }

        private void RenderSpace(RaceSimulation race, Transform car)
        {
            var s = race.SpaceGame;
            spaceRoot.gameObject.SetActive(true); SpaceVisible = true;
            var speed = s.Phase == SpacePhase.Flight ? SpaceBattle.Speed * 3 : SpaceBattle.Speed;
            var travel = s.Elapsed * speed;
            for (var i = 0; i < stars.Count; i++)
            {
                var st = stars[i]; var baseZ = (i * 37 % 220);
                st.gameObject.SetActive(i<(RLVisuals.Ultra?StarCount:140));
                if(!st.gameObject.activeSelf)continue;
                st.localPosition = new Vector3(st.localPosition.x, st.localPosition.y, Mathf.Repeat(baseZ - travel, 220) - 20);
                st.localScale = new Vector3(.08f, .08f, s.Phase == SpacePhase.Flight ? 4 : .9f);
            }
            for (var i = 0; i < spaceEnemies.Count; i++)
            {
                var e = s.Enemies[i]; var view = spaceEnemies[i];
                view.gameObject.SetActive(e.Active);
                if (!e.Active) continue;
                view.localPosition = new Vector3(e.X, 0, ToUnityZ(e.Z, SpaceBattle.PlayerZ));
                view.localRotation = Quaternion.Euler(0, -e.Heading * Mathf.Rad2Deg, 0);
            }
            for (var i = 0; i < bullets.Count; i++)
            {
                var b = s.Bullets[i]; bullets[i].gameObject.SetActive(b.Active);
                if (b.Active) { bullets[i].localPosition = new Vector3(b.X, .6f, ToUnityZ(b.Z, SpaceBattle.PlayerZ)); bullets[i].localRotation = Quaternion.Euler(0, Mathf.Atan2(b.Vx, SpaceBattle.ShotSpeed) * Mathf.Rad2Deg, 0); }
            }
            for (var i = 0; i < enemyShots.Count; i++)
            {
                var p = s.EnemyShots[i]; enemyShots[i].gameObject.SetActive(p.Active);
                if (p.Active) enemyShots[i].localPosition = new Vector3(p.X, .6f, ToUnityZ(p.Z, SpaceBattle.PlayerZ));
            }
            for (var i = 0; i < spacePickups.Count; i++)
            {
                var p = s.Pickups[i]; spacePickups[i].gameObject.SetActive(p.Active && car!=null);
                if (p.Active && car!=null)
                {
                    spacePickups[i].localPosition = new Vector3(p.X, .8f, ToUnityZ(p.Z, SpaceBattle.PlayerZ));
                    spacePickups[i].localScale = Vector3.one * (p.Big ? 3.2f : 2);
                    spacePickups[i].localRotation = Quaternion.Euler(45,0,0);
                }
            }
            spaceHeadlights.gameObject.SetActive(car != null);
            if (car == null) return;
            var y = 0f; var roll = s.HitFlash > 0 ? Mathf.Sin(s.HitFlash * 40) * 8 : 0;
            var pitch = 0f;
            if (s.Phase == SpacePhase.Return)
            {
                var r = SpaceBattle.ReturnMotion(s.PhaseTime / (s.Collision ? SpaceBattle.CollisionReturn : SpaceBattle.SuccessReturn), s.Collision);
                y = r.x; roll += r.y * Mathf.Rad2Deg; pitch = r.z * Mathf.Rad2Deg;
            }
            car.localPosition = new Vector3(s.PlayerX, y, CarZ);
            car.localRotation = Quaternion.Euler(pitch, 0, roll);
            spaceHeadlights.SetPositionAndRotation(car.position, car.rotation);
        }

        /// <summary>World-space direction the player's space headlights point.</summary>
        public Vector3 HeadlightDirection => spaceHeadlights.forward;
    }
}
