using System;
using System.Collections.Generic;

namespace Louder
{
    class AudioSession
    {
        public readonly int ProcessId;
        readonly IChannelAudioVolume volumeControl;

        AudioSession(int processId, IChannelAudioVolume volumeControl)
        {
            ProcessId = processId;
            this.volumeControl = volumeControl;
        }

        public static List<AudioSession> GetAll()
        {
            var sessions = new List<AudioSession>();
            IAudioSessionEnumerator enumerator;
            AudioDevice.ActivateOnDefaultOutput<IAudioSessionManager2>().GetSessionEnumerator(out enumerator);

            int count;
            enumerator.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                IAudioSessionControl2 control;
                int processId;
                enumerator.GetSession(i, out control);
                if (control.GetProcessId(out processId) >= 0) sessions.Add(new AudioSession(processId, (IChannelAudioVolume)control));
            }
            return sessions;
        }

        // Channel volume is separate from the volume shown in the mixer and in the app itself.
        public bool SetChannelVolume(float volume)
        {
            bool changed = false;
            Guid eventContext = Guid.Empty;
            int channels;
            volumeControl.GetChannelCount(out channels);
            for (int channel = 0; channel < channels; channel++)
            {
                float current;
                volumeControl.GetChannelVolume(channel, out current);
                if (Math.Abs(current - volume) < 1e-4f) continue;
                volumeControl.SetChannelVolume(channel, volume, ref eventContext);
                changed = true;
            }
            return changed;
        }
    }
}
