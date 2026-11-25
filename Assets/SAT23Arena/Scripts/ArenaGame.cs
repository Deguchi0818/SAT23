using System;
using UnityEngine;

namespace SAT23.Arena
{
    internal enum MatchPhase { Title, Intro, Play, RoundEnd, Result }
    internal enum CueKind { Start, Dash, Throw, Hit, Guard, Bounce, Out, Tick, End }

    internal readonly struct ArenaCue
    {
        public readonly CueKind Kind;
        public readonly Vector2 Point;
        public readonly int Fighter;
        public readonly string Text;
        public ArenaCue(CueKind kind, Vector2 point, int fighter, string text)
        {
            Kind = kind; Point = point; Fighter = fighter; Text = text;
        }
    }

    internal sealed class ArenaGame
    {
        public const int TotalRounds = 4;
        public const float RoundDuration = 40f;
        public readonly ArenaCourt Court = new ArenaCourt();
        public readonly ArenaFighter[] Fighters =
        {
            new ArenaFighter(0, "キミ", new Color32(14,165,233,255)),
            new ArenaFighter(1, "アカマル", new Color32(244,63,94,255)),
            new ArenaFighter(2, "キイロ", new Color32(245,158,11,255)),
            new ArenaFighter(3, "ミドリ", new Color32(16,185,129,255))
        };
        public readonly int[] Ranking = { 0, 1, 2, 3 };
        private readonly ArenaCpu[] rivals;
        private readonly System.Random random;
        private float transition, freeze;
        public int Round { get; private set; }
        public float TimeLeft { get; private set; }
        public MatchPhase Phase { get; private set; }
        public string RoundMessage { get; private set; }
        public event Action<ArenaCue> Feedback;
        public int PointValue => Round == TotalRounds ? 2 : 1;

        public ArenaGame(int seed)
        {
            random = new System.Random(seed);
            rivals = new[] { new ArenaCpu(this, Fighters[1], 0.95f),
                             new ArenaCpu(this, Fighters[2], 0.88f),
                             new ArenaCpu(this, Fighters[3], 0.82f) };
            Round = 1;
            Court.SetRound(1);
        }

        public float Vary(float min, float max)
        {
            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }

        public void Begin()
        {
            foreach (var f in Fighters) { f.Score = 0; f.Knockouts = 0; }
            PrepareRound(1);
        }

        private void PrepareRound(int number)
        {
            Round = number;
            Court.SetRound(number);
            for (int i = 0; i < Fighters.Length; i++)
            {
                Vector2 dir = ArenaCourt.Direction((-135f + 90f * i) * Mathf.Deg2Rad);
                Fighters[i].Place(dir * (ArenaCourt.Radius * 0.52f));
            }
            foreach (var cpu in rivals) cpu.Reset();
            TimeLeft = RoundDuration;
            transition = 1.4f;
            freeze = 0f;
            RoundMessage = string.Empty;
            Phase = MatchPhase.Intro;
        }

        public void PlayerDown()
        {
            if (Phase == MatchPhase.Title || Phase == MatchPhase.Result) { Begin(); return; }
            if (Phase == MatchPhase.Play && Fighters[0].Press())
                Emit(CueKind.Dash, Fighters[0]);
        }

        public void PlayerUp()
        {
            if (Phase == MatchPhase.Play) Fighters[0].Release();
        }

        public void Tick(float dt)
        {
            if (Phase == MatchPhase.Title || Phase == MatchPhase.Result) return;
            if (Phase == MatchPhase.Intro || Phase == MatchPhase.RoundEnd)
            {
                transition -= dt;
                if (transition > 0f) return;
                if (Phase == MatchPhase.Intro)
                {
                    Phase = MatchPhase.Play;
                    Emit(CueKind.Start, Fighters[0]);
                }
                else if (Round < TotalRounds) PrepareRound(Round + 1);
                else
                {
                    Array.Sort(Ranking, CompareRanks);
                    Phase = MatchPhase.Result;
                }
                return;
            }
            if (freeze > 0f) { freeze -= dt; return; }

            int oldSecond = Mathf.CeilToInt(TimeLeft);
            TimeLeft = Mathf.Max(0f, TimeLeft - dt);
            int newSecond = Mathf.CeilToInt(TimeLeft);
            if (TimeLeft <= 0f) { EndRound(); return; }
            if (newSecond <= 5 && oldSecond > newSecond) Emit(CueKind.Tick, Fighters[0]);

            foreach (var cpu in rivals) cpu.Tick(dt);
            foreach (var f in Fighters) if (f.Alive) f.Move(Court, dt);
            ResolveBodies();
            foreach (var f in Fighters)
            {
                if (f.Alive && f.Position.magnitude > ArenaCourt.Radius + ArenaFighter.BodyRadius * 0.6f)
                    RingOut(f);
            }
            int survivors = 0;
            foreach (var f in Fighters)
            {
                if (!f.Alive) continue;
                survivors++;
                if (f.Hammer == HammerPhase.Orbit)
                {
                    f.Orbit(Court, dt);
                    if (f.ReleaseQueued)
                    {
                        f.Launch();
                        Emit(CueKind.Throw, f, f.Power >= 0.98f ? "フルパワー！" : null);
                        Fly(f, dt);
                    }
                    else CheckTouch(f);
                }
                else if (f.Hammer == HammerPhase.Flying) Fly(f, dt);
                else
                {
                    f.Reel(Court, dt);
                    CheckTouch(f);
                }
            }
            if (survivors <= 1) EndRound();
        }

        private void ResolveBodies()
        {
            for (int i = 0; i < Fighters.Length; i++)
            {
                var a = Fighters[i];
                if (!a.Alive) continue;
                for (int j = i + 1; j < Fighters.Length; j++)
                {
                    var b = Fighters[j];
                    if (!b.Alive) continue;
                    Vector2 delta = b.Position - a.Position;
                    float distance = delta.magnitude;
                    float overlap = 2f * ArenaFighter.BodyRadius - distance;
                    if (overlap <= 0f) continue;
                    Vector2 n = distance > 0.001f ? delta / distance : Vector2.right;
                    Vector2 shift = n * (overlap * 0.5f + 0.02f);
                    a.Position = Court.Clip(a.Position, a.Position - shift, ArenaFighter.BodyRadius);
                    b.Position = Court.Clip(b.Position, b.Position + shift, ArenaFighter.BodyRadius);
                    if (Vector2.Dot(b.Velocity - a.Velocity, n) > 20f) continue;
                    b.Velocity += n * (a.Stepping ? 420f : 180f);
                    a.Velocity -= n * (b.Stepping ? 420f : 180f);
                    if (a.Stepping) b.LastHitBy = a.Id;
                    if (b.Stepping) a.LastHitBy = b.Id;
                }
            }
        }

        private void Fly(ArenaFighter f, float dt)
        {
            float time = Mathf.Min(dt, Mathf.Max(0f, 0.75f - f.FlightTime));
            f.FlightTime += time;
            for (int i = 0; i < 3 && time > 0.00001f; i++)
            {
                float speed = f.BallVelocity.magnitude;
                if (speed < 1f) { f.Hammer = HammerPhase.Returning; return; }
                Vector2 dir = f.BallVelocity / speed;
                float chain = ArenaCourt.DistanceToChainEnd(f.Ball - f.Position, dir);
                float step = Mathf.Min(speed * time, chain);
                bool wall = Court.Cast(f.Ball, dir, step, ArenaFighter.BallRadius, out float distance, out Vector2 normal);
                ArenaFighter victim = null;
                foreach (var other in Fighters)
                {
                    if (other == f || !other.Alive || other.Grace > 0f) continue;
                    float entry = ArenaCourt.DiskEntry(f.Ball, dir, other.Position,
                        ArenaFighter.BallRadius + ArenaFighter.BodyRadius);
                    if (entry > distance || (wall && entry >= distance)) continue;
                    victim = other;
                    distance = entry;
                    wall = false;
                }
                f.Ball += dir * distance;
                if (victim != null) { Hit(f, victim, true); return; }
                if (wall)
                {
                    f.Ball += normal * 0.04f;
                    f.ReturnPath.Add(f.Ball);
                    f.BallVelocity -= 1.85f * Vector2.Dot(f.BallVelocity, normal) * normal;
                    Emit(CueKind.Bounce, f);
                    time -= distance / speed;
                }
                else
                {
                    if (step >= chain) f.Hammer = HammerPhase.Returning;
                    break;
                }
            }
            if (f.FlightTime >= 0.74999f) f.Hammer = HammerPhase.Returning;
        }

        private void CheckTouch(ArenaFighter owner)
        {
            const float range = ArenaFighter.BallRadius + ArenaFighter.BodyRadius;
            foreach (var other in Fighters)
            {
                if (other == owner || !other.Alive || other.Grace > 0f) continue;
                if ((other.Position - owner.Ball).sqrMagnitude >= range * range) continue;
                Hit(owner, other, false);
                break;
            }
        }

        private void Hit(ArenaFighter owner, ArenaFighter defender, bool flying)
        {
            if (defender.Stepping && defender.Stun <= 0f)
            {
                defender.Grace = 0.25f;
                owner.Hammer = HammerPhase.Returning;
                owner.CancelInput();
                owner.Velocity += (owner.Position - defender.Position).normalized * 260f;
                owner.LastHitBy = defender.Id;
                freeze = Mathf.Max(freeze, 0.04f);
                Emit(CueKind.Guard, defender, "はじき返し！");
                return;
            }
            Vector2 direction = flying ? owner.BallVelocity.normalized : (defender.Position - owner.Position).normalized;
            if (direction.sqrMagnitude < 0.01f) direction = owner.Aim;
            float force = flying ? 560f + 480f * owner.Power : 380f + 180f * owner.Charge;
            defender.Velocity = direction * force;
            defender.Stun = 0.65f;
            defender.Grace = 0.35f;
            defender.LastHitBy = owner.Id;
            defender.CancelInput();
            if (flying) owner.Hammer = HammerPhase.Returning;
            freeze = Mathf.Max(freeze, flying ? 0.075f : 0.045f);
            Emit(CueKind.Hit, defender, flying ? "ドゴーン！" : "バシッ！");
        }

        private void RingOut(ArenaFighter f)
        {
            f.Alive = false;
            f.CancelInput();
            string message = f.Name + "　場外！";
            if (f.LastHitBy >= 0 && f.LastHitBy != f.Id)
            {
                ArenaFighter scorer = Fighters[f.LastHitBy];
                scorer.Score += PointValue;
                scorer.Knockouts++;
                message = scorer.Name + "　場外ホームラン！ +" + PointValue + "pt";
            }
            freeze = Mathf.Max(freeze, 0.06f);
            Emit(CueKind.Out, f, message);
        }

        private void EndRound()
        {
            if (Phase != MatchPhase.Play) return;
            int alive = 0;
            ArenaFighter last = null;
            foreach (var f in Fighters)
            {
                f.CancelInput();
                if (!f.Alive) continue;
                f.Score += PointValue;
                alive++;
                last = f;
            }
            if (alive == 1) RoundMessage = last.Name + " のこった！　+" + PointValue + "pt";
            else if (alive > 1) RoundMessage = "タイムアップ！　生き残り +" + PointValue + "pt";
            else RoundMessage = "全員 場外！";
            transition = 2.2f;
            Phase = MatchPhase.RoundEnd;
            Emit(CueKind.End, Fighters[0]);
        }

        private int CompareRanks(int a, int b)
        {
            int score = Fighters[b].Score.CompareTo(Fighters[a].Score);
            if (score != 0) return score;
            int ko = Fighters[b].Knockouts.CompareTo(Fighters[a].Knockouts);
            return ko != 0 ? ko : a.CompareTo(b);
        }

        private void Emit(CueKind kind, ArenaFighter f, string label = null)
        {
            Vector2 point = kind == CueKind.Throw || kind == CueKind.Bounce ? f.Ball : f.Position;
            Feedback?.Invoke(new ArenaCue(kind, point, f.Id, label));
        }
    }
}
