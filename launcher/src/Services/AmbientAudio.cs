// Plays the launcher's ambient loop (an original synthesized track embedded in the exe).
using System;
using System.IO;
using System.Media;

namespace KR2Launcher.Services
{
    public sealed class AmbientAudio : IDisposable
    {
        SoundPlayer player;
        Stream stream;
        public bool Playing { get; private set; }

        public void Play()
        {
            if (Playing) return;
            try
            {
                if (player == null)
                {
                    stream = typeof(AmbientAudio).Assembly.GetManifestResourceStream("KR2Launcher.ambient.wav");
                    if (stream == null) return;
                    player = new SoundPlayer(stream);
                    player.Load();
                }
                player.PlayLooping();
                Playing = true;
            }
            catch (Exception) { Playing = false; }   // no audio device: stay silent
        }

        public void Stop()
        {
            try { player?.Stop(); } catch (Exception) { }
            Playing = false;
        }

        public void Dispose()
        {
            Stop();
            player?.Dispose();
            stream?.Dispose();
            player = null; stream = null;
        }
    }
}
