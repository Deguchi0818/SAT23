using System.Collections.Generic;
using UnityEngine;

namespace SAT23.Arena
{
    internal sealed class ArenaSound
    {
        private const int Rate = 22050;
        private readonly AudioSource fx, music;
        private readonly Dictionary<CueKind,AudioClip> sounds = new Dictionary<CueKind,AudioClip>();
        private readonly AudioClip normalLoop, finalLoop;
        private int lastRound;
        public bool Muted { get; private set; }

        public ArenaSound(GameObject owner)
        {
            fx = owner.AddComponent<AudioSource>();
            fx.playOnAwake = false; fx.spatialBlend = 0f; fx.volume = 0.52f;
            music = owner.AddComponent<AudioSource>();
            music.playOnAwake = false; music.spatialBlend = 0f; music.loop = true; music.volume = 0.20f;
            sounds[CueKind.Dash] = Chirp("Step",240f,110f,0.075f);
            sounds[CueKind.Throw] = Chirp("Throw",560f,170f,0.145f);
            sounds[CueKind.Hit] = Chirp("Hit",170f,42f,0.21f);
            sounds[CueKind.Guard] = Chirp("Parry",580f,1180f,0.15f);
            sounds[CueKind.Out] = Chirp("Ring out",880f,130f,0.45f);
            sounds[CueKind.Bounce] = Chirp("Bumper",310f,145f,0.11f);
            sounds[CueKind.Tick] = Chirp("Countdown",890f,860f,0.075f);
            sounds[CueKind.Start] = Chirp("Gong",460f,345f,0.43f);
            sounds[CueKind.End] = Chirp("Round end",520f,260f,0.53f);
            normalLoop = MakeLoop(0.185f);
            finalLoop = MakeLoop(0.145f);
        }

        public void Toggle()
        {
            Muted = !Muted;
            fx.mute = music.mute = Muted;
        }

        public void Play(ArenaCue cue) { fx.PlayOneShot(sounds[cue.Kind]); }

        public void Sync(ArenaGame game)
        {
            if (game.Phase == MatchPhase.Title || game.Phase == MatchPhase.Result)
            {
                if (music.isPlaying) music.Stop();
                lastRound = 0;
                return;
            }
            if (lastRound == game.Round) return;
            lastRound = game.Round;
            music.clip = game.Round == 4 ? finalLoop : normalLoop;
            music.Play();
        }

        private static AudioClip Chirp(string name, float from, float to, float duration)
        {
            int count = Mathf.CeilToInt(Rate * duration);
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                phase += 2f * Mathf.PI * Mathf.Lerp(from,to,t) / Rate;
                float envelope = Mathf.Min(t * 35f,1f) * (1f - t) * (1f - t);
                data[i] = (Mathf.Sin(phase) + 0.25f * Mathf.Sin(phase * 2f)) * 0.5f * envelope;
            }
            return Clip(name,data);
        }

        private static AudioClip MakeLoop(float seconds)
        {
            float[] notes = {130.81f,130.81f,164.81f,196f,174.61f,174.61f,196f,246.94f};
            int step = Mathf.RoundToInt(seconds * Rate);
            var data = new float[step * notes.Length];
            for (int n = 0; n < notes.Length; n++)
            {
                for (int i = 0; i < step; i++)
                {
                    float t = (float)i / step;
                    float envelope = Mathf.Min(t * 28f,1f) * Mathf.Pow(1f - t, 3f);
                    float phase = 2f * Mathf.PI * notes[n] * i / Rate;
                    data[n*step + i] = (Mathf.Sin(phase) + 0.22f*Mathf.Sin(2f*phase)) * envelope * 0.48f;
                }
            }
            return Clip("Arena beat",data);
        }

        private static AudioClip Clip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name,data.Length,1,Rate,false);
            clip.SetData(data,0);
            return clip;
        }

        public void Dispose()
        {
            if (fx != null) fx.Stop();
            if (music != null) music.Stop();
            foreach (AudioClip clip in sounds.Values) Object.Destroy(clip);
            Object.Destroy(normalLoop); Object.Destroy(finalLoop);
        }
    }
}
