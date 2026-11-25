using UnityEngine;

namespace SAT23.Duel
{
    public sealed class DuelCpu
    {
        private readonly DuelFighter self;
        private readonly DuelFighter rival;
        private readonly Vector2 center;
        private readonly float radius;

        private float nextDecision;
        private float startedHold;
        private float requestedCharge;
        private float lastSample;
        private float bestAim;

        private Vector2 previousRival;
        private Vector2 rivalMotion;

        public DuelCpu(DuelFighter self, DuelFighter rival, Vector2 center, float radius)
        {
            this.self = self;
            this.rival = rival;
            this.center = center;
            this.radius = radius;

            previousRival = rival.Position;
            lastSample = Time.time;
            nextDecision = Time.time + 0.45f;
        }

        public void Tick()
        {
            if (Time.time < nextDecision) return;
            nextDecision = Time.time + 0.075f;

            // 相手の直近の移動から、投げた鉄球が届く頃の位置を予測する。
            float elapsed = Mathf.Max(Time.time - lastSample, 0.001f);
            Vector2 measuredMotion = (rival.Position - previousRival) / elapsed;
            rivalMotion = Vector2.Lerp(
                rivalMotion, Vector2.ClampMagnitude(measuredMotion, 5f), 0.5f);

            previousRival = rival.Position;
            lastSample = Time.time;

            if (!self.Ready) return;

            Vector2 toRival = rival.Position - self.Position;
            Vector2 outward = (rival.Position - center).normalized;
            float myEdge = Vector2.Distance(self.Position, center) / radius;
            float theirEdge = Vector2.Distance(rival.Position, center) / radius;

            if (self.Armed)
            {
                Vector2 fromBall = rival.Position - self.BallPosition;
                float leadTime = Mathf.Min(fromBall.magnitude / 8f, 0.35f);
                Vector2 intercept = fromBall + rivalMotion * leadTime;

                float alignment = Vector2.Dot(self.Aim, intercept.normalized);
                float age = Time.time - startedHold;

                bool overlapping = fromBall.magnitude <= 0.66f;
                bool linedUp = overlapping || alignment > 0.967f;

                // 長く待った場合は、狙いが最も合う瞬間を過ぎたら投げる。
                bool missedPeak = age > 3.1f
                    && bestAim > 0.55f
                    && alignment < bestAim - 0.035f;

                if ((linedUp && self.Charge >= requestedCharge)
                    || missedPeak || age > 4.2f)
                {
                    self.Release();
                    nextDecision = Time.time + 0.22f;
                }

                bestAim = age > 3.1f ? Mathf.Max(bestAim, alignment) : -1f;
                return;
            }

            // 今押した場合の踏み込み先を調べる。
            Vector2 projected = self.Position + self.Aim * self.DashDistance;
            float landing = Vector2.Distance(projected, center) / radius;
            if (landing > 0.94f) return;

            float approach = Vector2.Dot(self.Aim, toRival.normalized);
            float pushOut = Vector2.Dot(toRival.normalized, outward);
            float attack = approach + Mathf.Max(0f, pushOut) * theirEdge * 0.5f;

            // 相手から見てリング中央側に立つと、命中時に外へ押しやすい。
            Vector2 behind = rival.Position - outward * 1.55f;
            float reposition = Vector2.Dot(self.Aim, (behind - self.Position).normalized);

            float retreat = myEdge > 0.68f
                ? (myEdge - landing) * 6f + myEdge
                : 0f;

            bool safeRetreat = retreat > 1.05f && landing < myEdge;
            bool goodPosition = reposition > 0.86f
                && (pushOut < 0.35f || toRival.magnitude < 1.25f);

            if (!safeRetreat && !goodPosition && (attack < 0.83f || myEdge > 0.82f))
                return;

            self.Press();
            startedHold = Time.time;

            // リング際で外向きに当てられるなら、溜めを待たずに投げる。
            requestedCharge = theirEdge > 0.68f && pushOut > 0.45f ? 0f : 0.65f;
            bestAim = -1f;
        }
    }
}