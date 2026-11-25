using UnityEngine;

namespace SAT23.Arena
{
    internal sealed class ArenaCpu
    {
        private readonly ArenaFighter self;
        private readonly ArenaGame game;
        private readonly float skill;
        private float nextThink, desiredCharge;
        private ArenaFighter target;

        public ArenaCpu(ArenaGame game, ArenaFighter self, float skill)
        {
            this.game = game;
            this.self = self;
            this.skill = skill;
        }

        public void Reset()
        {
            nextThink = 0.22f + self.Id * 0.11f;
            desiredCharge = 0f;
            target = null;
        }

        public void Tick(float dt)
        {
            nextThink -= dt;
            if (nextThink > 0f || !self.CanAct) return;
            nextThink = Mathf.Lerp(0.15f, 0.06f, skill) * game.Vary(0.85f, 1.15f);
            target = PickTarget();
            if (target == null) return;

            Vector2 toTarget = target.Position - self.Position;
            float edge = self.Position.magnitude / ArenaCourt.Radius;
            Vector2 landing = self.Position + self.Aim * ArenaFighter.DashDistance;
            bool safe = game.Court.SafeLanding(landing);
            if (self.Held)
            {
                Vector2 toward = target.Position - self.Ball;
                float lead = Mathf.Clamp(toward.magnitude / Mathf.Lerp(520f, 1000f, self.Charge), 0f, 0.23f);
                Vector2 aim = (toward + target.Velocity * lead * 0.7f).normalized;
                float alignment = Vector2.Dot(self.Aim, aim);
                bool facing = alignment > Mathf.Lerp(0.93f, 0.98f, skill);
                bool close = toward.sqrMagnitude < 28f * 28f;
                bool inRange = toward.magnitude < ArenaCourt.ChainLength;
                if (((facing || close) && inRange && self.Charge >= desiredCharge)
                    || self.HeldTime > 3.8f)
                    self.Release();
                return;
            }

            // Holding an attack commits the CPU too. It can parry only during its short step.
            if (safe && IncomingHammer() && self.Press())
            {
                desiredCharge = 0f;
                return;
            }
            bool inward = Vector2.Dot(self.Aim, -self.Position.normalized) > 0.68f;
            if (edge > 0.77f && !game.Court.HasBumper(self.Position))
            {
                if (safe && inward && self.Press()) desiredCharge = 0f;
                return;
            }
            if (!safe) return;

            Vector2 outward = target.Position.normalized;
            Vector2 insideTarget = target.Position - outward * 80f;
            bool takeInside = Vector2.Dot(self.Aim, (insideTarget - self.Position).normalized) > 0.88f;
            float facingTarget = Vector2.Dot(self.Aim, toTarget.normalized);
            bool exposed = target.Position.magnitude > ArenaCourt.Radius * 0.62f
                           && game.Court.OpensBehind(target.Position, toTarget.normalized);
            if (facingTarget < 0.76f && !takeInside) return;
            if (self.Press())
                desiredCharge = exposed ? 0.1f : game.Vary(0.40f, 0.78f);
        }

        private ArenaFighter PickTarget()
        {
            ArenaFighter best = null;
            float bestScore = float.NegativeInfinity;
            foreach (ArenaFighter rival in game.Fighters)
            {
                if (rival == self || !rival.Alive) continue;
                Vector2 to = rival.Position - self.Position;
                float outward = Vector2.Dot(to.normalized, rival.Position.normalized);
                float edge = rival.Position.magnitude / ArenaCourt.Radius;
                float score = 1.7f - to.magnitude / ArenaCourt.Radius
                            + Mathf.Max(outward, 0f) * edge;
                if (game.Court.OpensBehind(rival.Position, to.normalized)) score += edge * 0.5f;
                if (target == rival) score += 0.25f;
                if (rival.Grace > 0f) score -= 0.45f;
                if (score <= bestScore) continue;
                bestScore = score;
                best = rival;
            }
            return best;
        }

        private bool IncomingHammer()
        {
            foreach (ArenaFighter rival in game.Fighters)
            {
                if (rival == self || !rival.Alive || rival.Hammer != HammerPhase.Flying) continue;
                Vector2 velocity = rival.BallVelocity;
                float time = Vector2.Dot(self.Position - rival.Ball, velocity) /
                             Mathf.Max(1f, velocity.sqrMagnitude);
                if (time < 0f || time > 0.14f) continue;
                Vector2 intercept = rival.Ball + velocity * time;
                if ((intercept - self.Position).sqrMagnitude < 41f * 41f) return true;
            }
            return false;
        }
    }
}
