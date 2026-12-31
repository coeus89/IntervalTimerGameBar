using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;

namespace BuildOrderWidget
{
    /// <summary>
    /// Speaks narration through <see cref="SpeechSynthesizer"/> and a dedicated
    /// <see cref="MediaPlayer"/>. A newer announcement cancels whatever is in flight so
    /// speech does not lag behind the build order. Call from the UI thread.
    /// </summary>
    internal sealed class WidgetSpeechPlayer : IDisposable
    {
        private readonly SpeechSynthesizer _synth = new SpeechSynthesizer();
        private readonly MediaPlayer _player = new MediaPlayer
        {
            AudioCategory = MediaPlayerAudioCategory.Speech
        };

        private int _generation;

        public IReadOnlyList<VoiceOption> Voices { get; } =
            SpeechSynthesizer.AllVoices
                .Select(v => new VoiceOption(v.Id, v.DisplayName + " (" + v.Language + ")"))
                .ToList();

        public void Cancel()
        {
            _generation++;
            try
            {
                _player.Pause();
                _player.Source = null;
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("speech-cancel", ex);
            }
        }

        public async Task SpeakAsync(string text, string voiceId, double rate, double volume)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            var generation = ++_generation;
            try
            {
                _player.Pause();
                _player.Source = null;

                _synth.Voice = ResolveVoice(voiceId);
                _synth.Options.SpeakingRate = Clamp(rate, 0.5, 2.0);

                var stream = await _synth.SynthesizeTextToStreamAsync(text);
                if (generation != _generation)
                {
                    stream.Dispose();
                    return;
                }

                _player.Volume = Clamp(volume, 0.0, 1.0);
                _player.Source = MediaSource.CreateFromStream(stream, stream.ContentType);
                _player.Play();
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("speech", ex);
            }
        }

        public void Dispose()
        {
            Cancel();
            _player.Dispose();
            _synth.Dispose();
        }

        private static VoiceInformation ResolveVoice(string voiceId)
        {
            if (string.IsNullOrEmpty(voiceId)) return SpeechSynthesizer.DefaultVoice;
            return SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Id == voiceId)
                   ?? SpeechSynthesizer.DefaultVoice;
        }

        private static double Clamp(double v, double min, double max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
