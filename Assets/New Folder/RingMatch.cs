using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed class RingMatch : MonoBehaviour
{
    private const float ScoreNoticeSeconds = 1f;
    private const int RingOutlineSegments = 64;

    [SerializeField, Min(0.1f)] private float ringRadius = 3.25f;
    [SerializeField] private LineRenderer ringOutline;
    [SerializeField, Min(1f)] private float matchSeconds = 180f;
    [SerializeField, Min(0f)] private float respawnDelay = 1f;
    [SerializeField, Min(0f)] private float hitCreditSeconds = 2f;
    [SerializeField] private BallThrow[] fighters;

    private sealed class Participant
    {
        public readonly BallThrow Fighter;
        public readonly Rigidbody2D Body;
        public readonly Vector3 SpawnPosition;
        public readonly Quaternion SpawnRotation;
        public int Score;
        public int ScoreBeforeNotice;
        public float ScoreNoticeUntil;
        public Participant LastAttacker;
        public float HitCreditUntil;
        public bool IsOut;
        public float RespawnAt;

        public Participant(BallThrow fighter)
        {
            Fighter = fighter;
            Body = fighter.FighterBody;
            SpawnPosition = Body.transform.position;
            SpawnRotation = Body.transform.rotation;
        }
    }

    private readonly List<Participant> participants = new List<Participant>();
    private readonly Dictionary<Rigidbody2D, Participant> participantsByBody =
        new Dictionary<Rigidbody2D, Participant>();

    private readonly Vector3[] ringOutlinePoints = new Vector3[RingOutlineSegments];
    private LineRenderer drawnOutline;
    private Vector3 drawnCenter;
    private float drawnRadius;

    private float endsAt;
    private bool started;
    private string result;

    private void Start()
    {
        if (fighters == null || fighters.Length < 2)
        {
            Debug.LogError("Ring Match の Fighters に参加者を割り当ててください。", this);
            return;
        }

        foreach (BallThrow fighter in fighters)
        {
            if (fighter == null || !fighter.isActiveAndEnabled || fighter.FighterBody == null ||
                participantsByBody.ContainsKey(fighter.FighterBody))
            {
                Debug.LogError("Fighters に各キャラの有効な BallThrow を1つずつ入れ、Rb を設定してください。", this);
                return;
            }

            var participant = new Participant(fighter);
            if (IsOutside(participant.Body.position))
            {
                Debug.LogError($"{participant.Body.name} の開始位置をリング内に置いてください。", this);
                return;
            }

            participants.Add(participant);
            participantsByBody.Add(participant.Body, participant);
        }

        foreach (Participant participant in participants)
        {
            participant.Fighter.HitFighter += RecordHit;
        }

        endsAt = Time.time + matchSeconds;
        started = true;
    }

    private void RefreshRingOutline()
    {
        if (ringOutline == null) return;

        Vector3 center = transform.position;
        if (drawnOutline == ringOutline && drawnCenter == center && drawnRadius == ringRadius)
        {
            return;
        }

        for (int i = 0; i < ringOutlinePoints.Length; i++)
        {
            ringOutlinePoints[i] = GetRingPoint(center, i);
        }

        ringOutline.useWorldSpace = true;
        ringOutline.loop = true;
        ringOutline.positionCount = ringOutlinePoints.Length;
        ringOutline.SetPositions(ringOutlinePoints);

        drawnOutline = ringOutline;
        drawnCenter = center;
        drawnRadius = ringRadius;
    }

    private Vector3 GetRingPoint(Vector3 center, int index)
    {
        float angle = 2f * Mathf.PI * index / RingOutlineSegments;
        return center + new Vector3(
            Mathf.Cos(angle) * ringRadius,
            Mathf.Sin(angle) * ringRadius,
            0f
        );
    }

    private void OnDrawGizmosSelected()
    {
        Color previousColor = Gizmos.color;
        Gizmos.color = Color.white;

        Vector3 center = transform.position;
        Vector3 previous = GetRingPoint(center, 0);

        for (int i = 1; i <= RingOutlineSegments; i++)
        {
            Vector3 next = GetRingPoint(center, i % RingOutlineSegments);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }

        Gizmos.color = previousColor;
    }

    private bool IsOutside(Vector2 position)
    {
        Vector2 offset = position - (Vector2)transform.position;
        return offset.sqrMagnitude > ringRadius * ringRadius;
    }

    private void RecordHit(BallThrow attacker, Rigidbody2D targetBody)
    {
        if (!isActiveAndEnabled || !started || result != null || Time.time >= endsAt) return;

        if (!participantsByBody.TryGetValue(attacker.FighterBody, out Participant source) ||
            !participantsByBody.TryGetValue(targetBody, out Participant target))
        {
            return;
        }

        if (source == target || source.IsOut || target.IsOut) return;

        target.LastAttacker = source;
        target.HitCreditUntil = Time.time + hitCreditSeconds;
    }

    private void LateUpdate()
    {
        RefreshRingOutline();

        if (!started || result != null) return;

        float now = Time.time;
        if (now >= endsAt)
        {
            FinishMatch();
            return;
        }

        foreach (Participant participant in participants)
        {
            if (participant.IsOut)
            {
                if (now >= participant.RespawnAt)
                {
                    participant.Fighter.RespawnForRound(participant.SpawnPosition, participant.SpawnRotation);
                    participant.IsOut = false;
                }

                continue;
            }

            if (!IsOutside(participant.Body.position)) continue;

            if (participant.LastAttacker != null && now <= participant.HitCreditUntil)
            {
                Participant scorer = participant.LastAttacker;
                if (now >= scorer.ScoreNoticeUntil)
                {
                    scorer.ScoreBeforeNotice = scorer.Score;
                }

                scorer.Score++;
                scorer.ScoreNoticeUntil = now + ScoreNoticeSeconds;
            }

            participant.LastAttacker = null;
            participant.IsOut = true;
            participant.RespawnAt = now + respawnDelay;
            participant.Fighter.SuspendForRound(true);
        }
    }

    private void FinishMatch()
    {
        Participant winner = null;
        int highScore = -1;
        foreach (Participant participant in participants)
        {
            if (participant.Score > highScore)
            {
                highScore = participant.Score;
                winner = participant;
            }
            else if (participant.Score == highScore)
            {
                winner = null;
            }

            participant.Fighter.SuspendForRound(false);
        }

        result = winner == null ? "DRAW" : $"{winner.Body.name} WINS";
        Debug.Log(result, this);
    }

    private void OnGUI()
    {
        if (!started) return;

        float now = Time.time;
        int remaining = Mathf.CeilToInt(Mathf.Max(0f, endsAt - now));

        GUILayout.BeginArea(new Rect(12f, 12f, 240f, 170f), GUI.skin.box);
        GUILayout.Label(result ?? $"TIME  {remaining / 60}:{remaining % 60:00}");
        foreach (Participant participant in participants)
        {
            string scoreNotice = now < participant.ScoreNoticeUntil
                ? $"  (+{participant.Score - participant.ScoreBeforeNotice})"
                : "";

            GUILayout.Label($"{participant.Body.name}   {participant.Score}{scoreNotice}");
        }
        GUILayout.EndArea();
    }

    private void OnDestroy()
    {
        foreach (Participant participant in participants)
        {
            if (participant.Fighter != null)
            {
                participant.Fighter.HitFighter -= RecordHit;
            }
        }
    }
}
