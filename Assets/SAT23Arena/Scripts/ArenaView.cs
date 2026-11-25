using System.Collections.Generic;
using UnityEngine;

namespace SAT23.Arena
{
    public sealed class ArenaView : MonoBehaviour
    {
        internal const float Unit = 0.01f;
        [SerializeField] private Camera arenaCamera;
        [SerializeField] private SpriteRenderer floor;
        [SerializeField] private Sprite[] courts;
        [SerializeField] private SpriteRenderer[] bodies;
        [SerializeField] private SpriteRenderer[] balls;
        [SerializeField] private Sprite whiteDisc;
        [SerializeField] private Material ink;

        private static readonly Color32 Navy = new Color32(15, 23, 42, 255);
        private static readonly Color32 Gold = new Color32(251, 191, 36, 255);
        private readonly ActorArt[] art = new ActorArt[4];
        private readonly List<Spark> sparks = new List<Spark>(160);
        private readonly List<Wave> waves = new List<Wave>(24);
        private readonly List<Callout> words = new List<Callout>(16);
        private ArenaStrokes strokes;
        private int displayedRound;
        private float shake;
        private float shakePower;
        internal IReadOnlyList<Callout> Words => words;
        internal struct Callout { public Vector2 Point; public float Life; public string Text; public Color Color; }
        private struct Spark { public Vector2 Point, Velocity; public float Life; public Color32 Color; }
        private struct Wave { public Vector2 Point; public float Life, Max; public Color32 Color; }

        private sealed class ActorArt
        {
            public SpriteRenderer Body, Ball, BodyRim, BallRim, BallStripe, Shine, Glow;
            public readonly SpriteRenderer[] Whites = new SpriteRenderer[2], Pupils = new SpriteRenderer[2];
            public Transform Root => Body.transform.parent;
        }

        private SpriteRenderer Disc(Transform parent, string label, Color color, float diameter, int order)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var sprite = go.AddComponent<SpriteRenderer>();
            sprite.sprite = whiteDisc;
            sprite.sharedMaterial = ink;
            sprite.color = color;
            sprite.sortingOrder = order;
            go.transform.localScale = Vector3.one * (diameter * Unit / whiteDisc.bounds.size.x);
            return sprite;
        }

        internal void Build(ArenaGame game)
        {
            strokes = new ArenaStrokes(transform, ink);
            for (int i = 0; i < art.Length; i++)
            {
                ArenaFighter f = game.Fighters[i];
                var a = new ActorArt { Body = bodies[i], Ball = balls[i] };
                art[i] = a;
                a.BodyRim = Disc(a.Root, "Body outline", Navy, 44f, 6);
                a.BallRim = Disc(a.Root, "Hammer outline", Navy, 33f, 11);
                a.BallStripe = Disc(a.Root, "Team mark", f.Color, 16f, 13);
                a.Shine = Disc(a.Root, "Hammer shine", Color.white, 6.5f, 14);
                a.Glow = Disc(a.Root, "Charge glow", Gold, 45f, 5);
                for (int j = 0; j < 2; j++)
                {
                    a.Whites[j] = Disc(a.Root, "Eye", Color.white, 9.5f, 9);
                    a.Pupils[j] = Disc(a.Root, "Pupil", Navy, 4.8f, 10);
                }
            }
        }

        internal Vector2 ToScreen(Vector2 point)
        {
            Vector3 pos = arenaCamera.WorldToScreenPoint(point * Unit);
            return new Vector2(pos.x, Screen.height - pos.y);
        }

        private static void Place(SpriteRenderer sprite, Vector2 point)
        {
            sprite.transform.position = point * Unit;
        }

        internal void Draw(ArenaGame game, float dt)
        {
            if (displayedRound != game.Round || (game.Phase == MatchPhase.Intro && words.Count > 0))
            {
                displayedRound = game.Round;
                floor.sprite = courts[game.Round - 1];
                words.Clear(); sparks.Clear(); waves.Clear(); shake = 0f;
            }
            float ui = ArenaHud.Scale;
            float hud = 106f * ui;
            float space = Mathf.Max(1f, Mathf.Min(Screen.width - 18f * ui, Screen.height - hud - 16f * ui));
            float pxPerUnit = space / 632f;
            arenaCamera.orthographicSize = Screen.height * Unit / (2f * pxPerUnit);
            Vector2 center = Vector2.up * ((hud - 8f * ui) * Unit / (2f * pxPerUnit));
            shake = Mathf.Max(0f, shake - dt);
            float effect = shake * shakePower * Unit * 7f;
            float clock = Time.unscaledTime;
            center += new Vector2(Mathf.Sin(clock * 158f), Mathf.Cos(clock * 179f)) * effect;
            arenaCamera.transform.position = new Vector3(center.x, center.y, -10f);
            arenaCamera.backgroundColor = game.Round == 4 ? new Color32(49,16,66,255) : Navy;

            strokes.Clear();
            for (int i = 0; i < art.Length; i++)
            {
                var f = game.Fighters[i];
                var a = art[i];
                bool visible = f.Alive && game.Phase != MatchPhase.Title;
                if (a.Root.gameObject.activeSelf != visible) a.Root.gameObject.SetActive(visible);
                if (!visible) continue;
                Place(a.Body, f.Position); Place(a.BodyRim, f.Position);
                Place(a.Ball, f.Ball); Place(a.BallRim, f.Ball);
                Place(a.BallStripe, f.Ball); Place(a.Shine, f.Ball + new Vector2(-4f, 5f));
                bool hot = f.Charge > 0.72f || f.Hammer == HammerPhase.Flying;
                a.Glow.enabled = hot;
                if (hot)
                {
                    a.Glow.color = f.Hammer == HammerPhase.Flying
                        ? new Color32(244,63,94,125) : new Color32(251,191,36,170);
                    Place(a.Glow, f.Ball);
                }
                Vector2 gaze = (f.Ball - f.Position).normalized * 4f;
                for (int eye = 0; eye < 2; eye++)
                {
                    Vector2 pos = f.Position + gaze + new Vector2(eye == 0 ? -5.8f : 5.8f, 2.5f);
                    Place(a.Whites[eye], pos);
                    Place(a.Pupils[eye], pos + gaze * 0.27f);
                }
                strokes.Dashes(f.Position, f.Ball, 6f, 3f, 4.5f, new Color32(51,65,85,255));
                if (f.Id == 0 && f.CanAct && game.Phase == MatchPhase.Play)
                {
                    Color32 guide = f.Charge > 0.78f ? new Color32(230,49,83,175) : new Color32(2,132,199,170);
                    float range = Mathf.Min(90f + 140f * f.Charge,
                        ArenaCourt.DistanceToChainEnd(f.Ball - f.Position, f.Aim));
                    Vector2 tip = game.Court.Clip(f.Ball, f.Ball + f.Aim * range, ArenaFighter.BallRadius);
                    strokes.Dashes(f.Ball, tip, 8f, 7f, 3.5f, guide);
                }
                if (f.Held)
                {
                    strokes.Arc(f.Position, 25f, 1f, 3f, new Color32(15,23,42,60));
                    strokes.Arc(f.Position, 25f, f.Charge, 4.2f, f.Charge > 0.78f ? Gold : f.Color);
                }
                if (f.Stepping) strokes.Arc(f.Position, 31f, 1f, 3.5f, Gold);
            }
            DrawEffects(dt);
            strokes.Upload();
        }

        internal void Feedback(ArenaCue cue, ArenaGame game)
        {
            bool impact = cue.Kind == CueKind.Hit || cue.Kind == CueKind.Guard || cue.Kind == CueKind.Out;
            if (!impact && cue.Kind != CueKind.Throw && cue.Kind != CueKind.Bounce) return;
            Color32 c = cue.Kind == CueKind.Guard ? Gold : game.Fighters[cue.Fighter].Color;
            int count = impact ? 18 : 5;
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = ArenaCourt.Direction(i * 2.39996f + Time.unscaledTime);
                var spark = new Spark { Point = cue.Point, Velocity = dir * (65f + (i % 6) * 36f),
                    Life = 0.27f + (i % 5) * 0.035f, Color = i % 3 == 0 ? (Color32)Color.white : c };
                sparks.Add(spark);
            }
            if (impact)
            {
                waves.Add(new Wave { Point = cue.Point, Life = 0.33f,
                    Max = cue.Kind == CueKind.Out ? 110f : 78f, Color = c });
                shake = 0.13f;
                shakePower = cue.Kind == CueKind.Out ? 11f : 7f;
            }
            if (!string.IsNullOrEmpty(cue.Text))
            {
                Vector2 point = cue.Kind == CueKind.Out ? cue.Point * 0.62f : cue.Point;
                words.Add(new Callout { Point = point + Vector2.up * 28f, Text = cue.Text,
                    Life = 0.86f, Color = cue.Kind == CueKind.Guard ? (Color)Gold : Color.white });
            }
        }

        private void DrawEffects(float dt)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i]; s.Life -= dt;
                if (s.Life <= 0f) { sparks.RemoveAt(i); continue; }
                s.Point += s.Velocity * dt; sparks[i] = s;
                var c = s.Color; c.a = (byte)(255f * Mathf.Clamp01(s.Life * 6f));
                strokes.Line(s.Point, s.Point - s.Velocity * 0.025f, 3f, c);
            }
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                var w = waves[i]; w.Life -= dt;
                if (w.Life <= 0f) { waves.RemoveAt(i); continue; }
                waves[i] = w;
                float t = w.Life / 0.33f;
                var c = w.Color; c.a = (byte)(200f * t);
                strokes.Arc(w.Point, 8f + w.Max * (1f - t * t), 1f, 4f * t + 0.5f, c);
            }
            for (int i = words.Count - 1; i >= 0; i--)
            {
                var w = words[i]; w.Life -= dt;
                if (w.Life <= 0f) { words.RemoveAt(i); continue; }
                w.Point += Vector2.up * (35f * dt); words[i] = w;
            }
        }

        private void OnDestroy() { strokes?.Dispose(); }
    }
}
