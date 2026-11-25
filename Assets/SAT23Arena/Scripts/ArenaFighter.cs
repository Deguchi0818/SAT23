using System.Collections.Generic;
using UnityEngine;

namespace SAT23.Arena
{
    internal enum HammerPhase { Orbit, Flying, Returning }

    internal sealed class ArenaFighter
    {
        public const float BodyRadius = 20f;
        public const float BallRadius = 15f;
        public const float OrbitRadius = 56f;
        public const float DashDistance = 32f;
        public const float DashSeconds = 0.12f;
        public const float ChargeSeconds = 0.8f;
        public const float SpinSpeed = 120f * Mathf.Deg2Rad;

        public readonly int Id;
        public readonly string Name;
        public readonly Color32 Color;
        public readonly List<Vector2> ReturnPath = new List<Vector2>(32);
        public int Score;
        public int Knockouts;
        public int LastHitBy;
        public bool Alive;
        public Vector2 Position, Velocity, Ball, BallVelocity;
        public float Angle, Stun, Grace, DashLeft, HeldTime, Power, FlightTime;
        public bool Held, Stepping, ReleaseQueued;
        public Vector2 DashDirection, ChargeAnchor, ReleaseDirection;
        public HammerPhase Hammer;
        public Vector2 Aim => ArenaCourt.Direction(Angle);
        public float Charge => Held ? Mathf.Clamp01((HeldTime - DashSeconds) / ChargeSeconds) : 0f;
        public bool CanAct => Alive && Stun <= 0f && Hammer == HammerPhase.Orbit;

        public ArenaFighter(int id, string name, Color32 color)
        {
            Id = id;
            Name = name;
            Color = color;
        }

        public void Place(Vector2 position)
        {
            Position = position;
            Velocity = Vector2.zero;
            Angle = Mathf.Atan2(-position.y, -position.x);
            Ball = Position + Aim * OrbitRadius;
            BallVelocity = Vector2.zero;
            Hammer = HammerPhase.Orbit;
            Alive = true;
            LastHitBy = -1;
            Power = Stun = Grace = FlightTime = 0f;
            ReturnPath.Clear();
            CancelInput();
        }

        public bool Press()
        {
            if (!CanAct || Held || ReleaseQueued) return false;
            Held = true;
            HeldTime = 0f;
            DashDirection = Aim;
            DashLeft = DashSeconds;
            ChargeAnchor = Position;
            return true;
        }

        public void Release()
        {
            if (!Held || !CanAct || ReleaseQueued) return;
            ReleaseQueued = true;
            ReleaseDirection = Aim;
            Power = Charge;
        }

        public void CancelInput()
        {
            Held = Stepping = ReleaseQueued = false;
            HeldTime = DashLeft = 0f;
        }

        public void Move(ArenaCourt court, float dt)
        {
            Stun = Mathf.Max(0f, Stun - dt);
            Grace = Mathf.Max(0f, Grace - dt);
            Vector2 inputMove = Vector2.zero;
            Stepping = false;
            if (CanAct)
            {
                if (Held)
                {
                    if (!ReleaseQueued) HeldTime += dt;
                    if (DashLeft > 0f)
                    {
                        Stepping = true;
                        float step = Mathf.Min(dt, DashLeft);
                        inputMove = DashDirection * (DashDistance * step / DashSeconds);
                        DashLeft -= step;
                    }
                    else
                    {
                        Vector2 target = ChargeAnchor + Aim * (6f * Charge);
                        inputMove = Vector2.ClampMagnitude(target - Position, 100f * dt);
                    }
                }
                else
                {
                    Vector2 toCenter = -Position.normalized;
                    float wobble = Mathf.Cos(Angle) * 45f;
                    Velocity += (toCenter * 125f + Aim * wobble) * dt;
                }
            }
            // Knockback and recoil retain inertia even while voluntary movement is locked.
            Velocity *= Mathf.Pow(0.94f, 60f * dt);
            Vector2 movement = inputMove + Velocity * dt;
            Vector2 next = court.Clip(Position, Position + movement, BodyRadius);
            if ((next - (Position + movement)).sqrMagnitude > 0.0001f &&
                court.Cast(Position, movement.normalized, movement.magnitude, BodyRadius, out _, out Vector2 normal))
            {
                float intoWall = Vector2.Dot(Velocity, normal);
                if (intoWall < 0f) Velocity -= 1.65f * intoWall * normal;
            }
            Position = next;
            if (Stepping) ChargeAnchor = Position;
        }

        public void Orbit(ArenaCourt court, float dt)
        {
            if (!ReleaseQueued) Angle = Mathf.Repeat(Angle + SpinSpeed * dt, 2f * Mathf.PI);
            Vector2 tip = court.Clip(Position, Position + Aim * OrbitRadius, BallRadius);
            Ball = court.Clip(Ball, tip, BallRadius);
        }

        public void Launch()
        {
            Vector2 direction = ReleaseDirection;
            CancelInput();
            BallVelocity = direction * Mathf.Lerp(520f, 1000f, Power);
            Velocity -= direction * Mathf.Lerp(65f, 120f, Power);
            FlightTime = 0f;
            ReturnPath.Clear();
            ReturnPath.Add(Ball);
            Hammer = HammerPhase.Flying;
        }

        public void Reel(ArenaCourt court, float dt)
        {
            Vector2 offset = Ball - Position;
            float distance = offset.magnitude;
            float travel = 780f * dt;
            Vector2 inward = distance > 0.001f ? -offset / distance : -Aim;
            if (!court.ClearReturnPath(Ball, Position))
            {
                while (ReturnPath.Count > 0)
                {
                    int last = ReturnPath.Count - 1;
                    Vector2 mark = ReturnPath[last];
                    if ((Ball - mark).sqrMagnitude > 0.1f && court.ClearReturnPath(Ball, mark))
                    {
                        Ball = Vector2.MoveTowards(Ball, mark, travel);
                        return;
                    }
                    ReturnPath.RemoveAt(last);
                }
                Vector2 waypoint = court.ReturnWaypoint(Ball, Position);
                Ball = court.Clip(Ball, Vector2.MoveTowards(Ball, waypoint, travel), BallRadius);
                return;
            }

            if (distance <= OrbitRadius + 0.5f)
            {
                if (distance > 0.001f) Angle = Mathf.Atan2(offset.y, offset.x);
                Hammer = HammerPhase.Orbit;
                ReturnPath.Clear();
                return;
            }

            float blend = 1f - Mathf.Clamp01((distance - OrbitRadius) / (3f * OrbitRadius));
            float turn = 1.55f * blend * dt;
            Vector2 radial = ArenaCourt.Direction(Mathf.Atan2(offset.y, offset.x) + turn);
            Vector2 curved = Position + radial * Mathf.Max(OrbitRadius, distance - travel);
            Vector2 target = Vector2.MoveTowards(Ball, curved, travel);
            Vector2 moved = court.Clip(Ball, target, BallRadius);
            if ((moved - target).sqrMagnitude > 0.01f)
                moved = court.Clip(Ball, Ball + inward * Mathf.Min(distance, travel), BallRadius);
            Ball = moved;
        }
    }
}
