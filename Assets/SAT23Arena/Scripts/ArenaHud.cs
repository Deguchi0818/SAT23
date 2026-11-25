using UnityEngine;

namespace SAT23.Arena
{
    internal sealed class ArenaHud
    {
        private static readonly Color32 Ink = new Color32(15,23,42,255);
        private static readonly Color32 Slate = new Color32(71,85,105,255);
        private static readonly Color32 Amber = new Color32(251,191,36,255);
        private static readonly Color32 Rose = new Color32(225,49,81,255);
        private static readonly Color32 Sky = new Color32(14,165,233,255);
        private static readonly Color32 Mint = new Color32(52,211,153,255);
        private readonly Font font;
        private GUIStyle style;

        internal ArenaHud(Font font) { this.font = font; }
        internal static float Scale => Mathf.Max(0.1f, Mathf.Min(Screen.width / 660f, Screen.height / 750f));
        private static float W => Screen.width / Scale;
        private static float H => Screen.height / Scale;
        internal static Rect MuteRect => new Rect(W - 86f, 10f, 76f, 38f);

        internal static Rect ButtonRect(MatchPhase phase)
        {
            float height = phase == MatchPhase.Result ? 468f : 396f;
            return new Rect(W * 0.5f - 214f, (H + height) * 0.5f - 70f, 428f, 48f);
        }

        private static void Fill(Rect r, Color color, float radius = 0f)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
        }

        private static void Panel(Rect r, Color fill, float radius = 13f, float edge = 3f)
        {
            Fill(new Rect(r.x, r.y + 3f, r.width, r.height), Ink, radius);
            Fill(r, Ink, radius);
            Fill(new Rect(r.x + edge, r.y + edge, r.width - 2f * edge, r.height - 2f * edge),
                 fill, Mathf.Max(0f, radius - edge));
        }

        private void Text(Rect r, string text, int size, Color color,
                          TextAnchor align = TextAnchor.MiddleCenter)
        {
            style.fontSize = size; style.alignment = align; style.normal.textColor = color;
            GUI.Label(r, text, style);
        }

        private void Tag(Rect r, string text, Color fill)
        {
            Panel(r, fill, 12f, 2f);
            Text(r, text, 14, Ink);
        }

        internal void Draw(ArenaGame game, ArenaView view, bool muted)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { font = font, fontStyle = FontStyle.Normal,
                    wordWrap = false, clipping = TextClipping.Clip, padding = new RectOffset(0,0,0,0) };
            }
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
            if (game.Phase == MatchPhase.Title) Title();
            else if (game.Phase == MatchPhase.Result) Result(game);
            else
            {
                DrawNames(game, view);
                Scoreboard(game);
                if (game.Phase == MatchPhase.Intro || game.Phase == MatchPhase.RoundEnd)
                    RoundBanner(game);
                else if (!game.Fighters[0].Alive)
                {
                    var spectate = new Rect(W * 0.5f - 110f,H - 40f,220f,31f);
                    Panel(spectate, Color.white, 12f, 2f);
                    Text(spectate,"観戦中　つぎのラウンドで復帰",14,Slate);
                }
            }
            Panel(MuteRect, Color.white);
            Text(MuteRect, muted ? "音  OFF" : "音  ON", 15, Ink);
            GUI.matrix = saved;
        }

        private void Title()
        {
            Fill(new Rect(0, 0, W, H), new Color(0.06f,0.09f,0.16f,0.66f));
            var card = new Rect(W * 0.5f - 246f, H * 0.5f - 198f, 492f, 396f);
            Panel(card, Color.white, 24f, 4f);
            float x = card.x, y = card.y;
            Tag(new Rect(x + 136f,y + 17f,220f,26f), "4人バトル　／　全4ラウンド", Amber);
            Text(new Rect(x,y + 53f,492f,41f),"グルグル・",31,Sky);
            Text(new Rect(x,y + 86f,492f,53f),"ハンマー投げバトル",40,Ink);
            Text(new Rect(x,y + 143f,492f,29f),"鉄球でライバルを リングのすき間から飛ばそう！",16,Slate);

            InputCard(x + 24f, y + 185f, "押す", "踏み込む", new Color32(224,242,254,255));
            InputCard(x + 176f, y + 185f, "長押し", "パワーを溜める", new Color32(254,243,199,255));
            InputCard(x + 328f, y + 185f, "離す", "正面へ投げる", new Color32(255,228,230,255));
            Text(new Rect(x,y + 275f,492f,35f),"Attack  ／  Enter  ／  クリック・タッチ",15,Slate);
            Rect button = ButtonRect(MatchPhase.Title);
            Panel(button, Amber);
            Text(button,"バトル開始！",24,Ink);
        }

        private void InputCard(float x, float y, string key, string action, Color color)
        {
            var r = new Rect(x,y,141f,78f);
            Panel(r,color,13f,2f);
            Text(new Rect(x,y + 8f,141f,23f),key,15,Slate);
            Text(new Rect(x,y + 35f,141f,29f),action,18,Ink);
        }

        private void DrawNames(ArenaGame game, ArenaView view)
        {
            foreach (var f in game.Fighters)
            {
                if (!f.Alive) continue;
                Vector2 p = view.ToScreen(f.Position - Vector2.up * 31f) / Scale;
                var rect = new Rect(p.x - 34f, p.y - 9f, 68f, 19f);
                Fill(rect, new Color32(15,23,42,215), 8f);
                Text(rect,f.Name,13,f.Id == 0 ? Amber : (Color32)Color.white);
                if (f.Held)
                {
                    p = view.ToScreen(f.Position + Vector2.up * 35f) / Scale;
                    Fill(new Rect(p.x - 24f, p.y, 48f, 7f), Ink, 3f);
                    Fill(new Rect(p.x - 23f, p.y + 1f, 46f * f.Charge, 5f), f.Charge > 0.78f ? Amber : Mint, 2f);
                }
                if (f.Stun > 0f)
                {
                    p = view.ToScreen(f.Position) / Scale;
                    var eyes = new Rect(p.x - 16f,p.y - 8f,32f,16f);
                    Fill(eyes,f.Color,5f);
                    Text(eyes,"× ×",14,Ink);
                }
            }
            foreach (var callout in view.Words)
            {
                Vector2 p = view.ToScreen(callout.Point) / Scale;
                float width = Mathf.Max(90f, callout.Text.Length * 16f + 18f);
                var rect = new Rect(Mathf.Clamp(p.x - width * 0.5f, 3f, W-width-3f),p.y - 14f,width,28f);
                Fill(rect,new Color32(15,23,42,215),10f);
                Text(rect,callout.Text,16,callout.Color);
            }
        }

        private void Scoreboard(ArenaGame game)
        {
            float width = Mathf.Min(770f,W - 20f);
            float x = (W-width) * 0.5f;
            Rect badge = new Rect(x, 10f, game.Round == 4 ? 245f : 156f, 38f);
            Panel(badge,Color.white);
            Text(badge,game.Round == 4 ? "ラウンド 4 / 4　得点2倍！" : "ラウンド " + game.Round + " / 4",18,Ink);
            var timer = new Rect(W * 0.5f - 65f, 10f, 130f, 38f);
            Panel(timer, game.TimeLeft <= 5f ? new Color32(255,228,230,255) : (Color32)Color.white);
            Text(timer,"のこり " + Mathf.CeilToInt(game.TimeLeft) + " 秒",18,game.TimeLeft <= 5f ? Rose : Ink);
            float cardWidth = (width - 24f) * 0.25f;
            for (int i = 0; i < game.Fighters.Length; i++)
            {
                ArenaFighter f = game.Fighters[i];
                var r = new Rect(x + i * (cardWidth+8f), 55f, cardWidth, 38f);
                Panel(r,f.Alive ? f.Color : new Color32(148,163,184,255),10f,2f);
                Text(new Rect(r.x+8f,r.y,r.width-62f,r.height),f.Name,16,Ink,TextAnchor.MiddleLeft);
                Text(new Rect(r.xMax-58f,r.y,50f,r.height),f.Score + " pt",18,Ink,TextAnchor.MiddleRight);
            }
        }

        private void RoundBanner(ArenaGame game)
        {
            bool end = game.Phase == MatchPhase.RoundEnd;
            var r = new Rect(W * 0.5f - 224f,H * 0.5f - 46f,448f,94f);
            Panel(r,end ? (Color32)new Color32(186,230,253,255) : Amber,18f,4f);
            string upper = end ? "ラウンド " + game.Round + " しゅうりょう"
                : game.Round == 4 ? "FINAL ROUND　得点2倍！" : "ROUND " + game.Round;
            Text(new Rect(r.x,r.y+10f,r.width,24f),upper,16,Slate);
            Text(new Rect(r.x,r.y+37f,r.width,45f),end ? game.RoundMessage : "バトル スタート！",24,Ink);
        }

        private void Result(ArenaGame game)
        {
            Fill(new Rect(0f,0f,W,H),new Color(0.06f,0.09f,0.16f,0.7f));
            var card = new Rect(W * 0.5f - 246f,H * 0.5f - 234f,492f,468f);
            Panel(card,Color.white,24f,4f);
            float x=card.x, y=card.y;
            Tag(new Rect(x+146f,y+16f,200f,27f),"全4ラウンド しゅうりょう！",Amber);
            int place = System.Array.IndexOf(game.Ranking,0) + 1;
            Text(new Rect(x,y+50f,492f,54f),place == 1 ? "1位　ゆうしょう！" : "キミは " + place + " 位！",35,Ink);
            for (int i = 0; i < 4; i++)
            {
                var f = game.Fighters[game.Ranking[i]];
                var r = new Rect(x+32f,y+116f+i*53f,428f,44f);
                Panel(r,f.Id == 0 ? new Color32(254,243,199,255) : new Color32(241,245,249,255),10f,2f);
                Fill(new Rect(r.x+10f,r.y+6f,32f,32f),f.Color,16f);
                Text(new Rect(r.x+10f,r.y+6f,32f,32f),(i+1).ToString(),17,Ink);
                Text(new Rect(r.x+54f,r.y,148f,r.height),f.Name,18,Ink,TextAnchor.MiddleLeft);
                Text(new Rect(r.xMax-165f,r.y,150f,r.height),f.Score+" pt　 /　"+f.Knockouts+" KO",17,Ink,TextAnchor.MiddleRight);
            }
            int kos = game.Fighters[0].Knockouts;
            string title = place == 1 ? (kos >= 5 ? "場外ホームラン王" : "スタジアム・チャンピオン")
                : kos >= 4 ? "ぶっとばしマスター" : place == 2 ? "ぎんメダルのせんし" : "ハンマー・チャレンジャー";
            Text(new Rect(x,y+336f,492f,40f),"キミの称号　" + title,18,Slate);
            var button=ButtonRect(MatchPhase.Result);
            Panel(button,Mint); Text(button,"もう1回 バトルする！",22,Ink);
        }
    }
}
