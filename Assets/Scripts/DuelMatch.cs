using UnityEngine;
using UnityEngine.InputSystem;

namespace SAT23.Duel
{
    [DefaultExecutionOrder(200)]
    public sealed class DuelMatch : MonoBehaviour
    {
        [SerializeField] private DuelFighter fighterTemplate;
        [SerializeField] private InputActionAsset controls;
        [SerializeField, Min(2f)] private float radius = 3.25f;
        [SerializeField, Min(1f)] private float seconds = 180f;

        private DuelFighter player;
        private DuelFighter cpu;
        private DuelCpu brain;
        private InputAction attack;

        private float deadline;
        private float restartAt;
        private string result;
        private Font font;
        private GUIStyle label;

        private void Awake()
        {
            attack = controls.FindAction("Player/Attack", true).Clone();

            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Yu Gothic", "Meiryo", "Hiragino Sans", "Noto Sans CJK JP", "Arial" },
                26);

            LineRenderer line = GetComponent<LineRenderer>();
            line.loop = true;
            line.useWorldSpace = false;
            line.positionCount = 96;
            line.startWidth = line.endWidth = 0.045f;

            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = i * 2f * Mathf.PI / line.positionCount;
                Vector3 point = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                line.SetPosition(i, point * radius);
            }
        }

        private void OnEnable() => attack.Enable();

        private void Start() => BeginRound();

        private void OnDisable()
        {
            attack.Disable();
            if (player != null) player.CancelCharge();
        }

        private void OnDestroy()
        {
            attack.Dispose();
            if (font != null) Destroy(font);
        }

        private DuelFighter Spawn(string fighterName, float x, Color color, bool faceLeft)
        {
            Vector3 position = transform.position + Vector3.right * x;
            DuelFighter fighter = Instantiate(fighterTemplate, position, Quaternion.identity);

            fighter.name = fighterName;
            fighter.Prepare(transform.position, color, faceLeft);
            fighter.gameObject.SetActive(true);
            return fighter;
        }

        private void BeginRound()
        {
            if (player != null) Destroy(player.gameObject);
            if (cpu != null) Destroy(cpu.gameObject);

            player = Spawn("Player", -radius * 0.45f, new Color(0.25f, 0.75f, 1f), false);
            cpu = Spawn("CPU", radius * 0.45f, new Color(1f, 0.43f, 0.27f), true);

            brain = new DuelCpu(cpu, player, transform.position, radius);
            deadline = Time.time + seconds;
            result = null;
        }

        private void Update()
        {
            if (result != null)
            {
                if (Time.time >= restartAt && attack.WasPressedThisFrame())
                    BeginRound();

                return;
            }

            if (attack.WasPressedThisFrame()) player.Press();
            if (attack.WasReleasedThisFrame()) player.Release();

            brain.Tick();
        }

        private void LateUpdate()
        {
            if (result != null) return;

            Vector2 center = transform.position;
            float radiusSquared = radius * radius;
            bool playerOut = (player.Position - center).sqrMagnitude > radiusSquared;
            bool cpuOut = (cpu.Position - center).sqrMagnitude > radiusSquared;

            if (!playerOut && !cpuOut && Time.time < deadline) return;

            if (playerOut && cpuOut) result = "同時リングアウト　引き分け";
            else if (playerOut) result = "CPU の勝ち";
            else if (cpuOut) result = "あなたの勝ち！";
            else result = "時間切れ　引き分け";

            player.Finish();
            cpu.Finish();
            restartAt = Time.time + 0.5f;
        }

        private void OnGUI()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label);
                label.alignment = TextAnchor.MiddleCenter;
                label.normal.textColor = Color.white;
                if (font != null) label.font = font;
            }

            label.fontSize = Mathf.Clamp(Screen.height / 27, 18, 42);
            int remaining = Mathf.CeilToInt(Mathf.Max(0f, deadline - Time.time));

            string heading = result
                ?? $"青  YOU     {remaining / 60:00}:{remaining % 60:00}     CPU  赤";

            Rect header = new Rect(0, 0, Screen.width, label.fontSize * 2);
            GUI.Box(header, GUIContent.none);
            GUI.Label(header, heading, label);

            label.fontSize = Mathf.Clamp(Screen.height / 39, 14, 30);

            string hint = result == null
                ? "押すと踏み込み　長押しで溜め　離して投げる"
                : "攻撃ボタンでもう一戦";

            Rect footer = new Rect(
                0, Screen.height - label.fontSize * 2, Screen.width, label.fontSize * 2);

            GUI.Label(footer, hint, label);
        }
    }
}