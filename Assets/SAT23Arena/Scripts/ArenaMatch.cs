using UnityEngine;
using UnityEngine.InputSystem;

namespace SAT23.Arena
{
    [RequireComponent(typeof(ArenaView))]
    public sealed class ArenaMatch : MonoBehaviour
    {
        [Tooltip("任意。既存の Player/Attack を使用する場合に設定します。")]
        [SerializeField] private InputActionAsset controls;
        [SerializeField] private Font hudFont;

        private const float SimStep = 1f / 120f;
        private ArenaGame game;
        private ArenaView view;
        private ArenaHud hud;
        private ArenaSound sound;
        private InputAction attack, mute;
        private float accumulator;
        private bool ignoreRelease;
        private bool mouseOrTouch;
        private Vector2 pointerDownPosition;

        private void Awake()
        {
            game = new ArenaGame(System.Environment.TickCount);
            view = GetComponent<ArenaView>();
            view.Build(game);
            hud = new ArenaHud(hudFont);
            sound = new ArenaSound(gameObject);
            game.Feedback += HandleCue;

            if (controls == null) controls = InputSystem.actions;
            InputAction original = controls == null ? null : controls.FindAction("Player/Attack");
            if (original != null) attack = original.Clone();
            else
            {
                attack = new InputAction("Attack", InputActionType.Button);
                attack.AddBinding("<Gamepad>/buttonWest");
                attack.AddBinding("<Keyboard>/enter");
                attack.AddBinding("<Keyboard>/space");
                attack.AddBinding("<Mouse>/leftButton");
                attack.AddBinding("<Touchscreen>/primaryTouch/press");
            }
            mute = new InputAction("Mute", InputActionType.Button);
            mute.AddBinding("<Keyboard>/m");
            mute.AddBinding("<Gamepad>/select");
        }

        private void OnEnable()
        {
            attack.started += RememberOrigin;
            mute.performed += ToggleMute;
            attack.Enable(); mute.Enable();
        }

        private void RememberOrigin(InputAction.CallbackContext ctx)
        {
            mouseOrTouch = ctx.control.device is Pointer;
            if (ctx.control.device is Pointer pointer)
                pointerDownPosition = pointer.position.ReadValue();
        }

        private void Down()
        {
            ignoreRelease = false;
            if (mouseOrTouch)
            {
                Vector2 p = pointerDownPosition;
                p = new Vector2(p.x, Screen.height-p.y) / ArenaHud.Scale;
                if (ArenaHud.MuteRect.Contains(p))
                {
                    sound.Toggle(); ignoreRelease = true; return;
                }
                if ((game.Phase == MatchPhase.Title || game.Phase == MatchPhase.Result)
                    && !ArenaHud.ButtonRect(game.Phase).Contains(p))
                {
                    ignoreRelease = true; return;
                }
            }
            game.PlayerDown();
        }

        private void Up()
        {
            if (!ignoreRelease) game.PlayerUp();
            ignoreRelease = false;
        }

        private void ToggleMute(InputAction.CallbackContext ctx) { sound.Toggle(); }

        private void Update()
        {
            // Press and release thresholds stay the same even with a custom Hold interaction.
            if (attack.WasPressedThisFrame()) Down();
            if (attack.WasReleasedThisFrame()) Up();
            float dt = Mathf.Min(0.10f, Time.deltaTime);
            accumulator += dt;
            while (accumulator >= SimStep)
            {
                game.Tick(SimStep);
                accumulator -= SimStep;
            }
            sound.Sync(game);
            view.Draw(game, dt);
        }

        private void HandleCue(ArenaCue cue) { sound.Play(cue); view.Feedback(cue,game); }
        private void OnGUI() { hud?.Draw(game,view,sound.Muted); }

        private void OnApplicationFocus(bool focused)
        {
            if (focused || game == null) return;
            ignoreRelease = true;
            game.Fighters[0].CancelInput();
        }

        private void OnDisable()
        {
            attack.started -= RememberOrigin;
            mute.performed -= ToggleMute;
            attack.Disable(); mute.Disable();
            game.Fighters[0].CancelInput();
        }

        private void OnDestroy()
        {
            if (game != null) game.Feedback -= HandleCue;
            attack?.Dispose(); mute?.Dispose(); sound?.Dispose();
        }
    }
}
