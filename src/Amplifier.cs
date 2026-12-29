using System;

namespace Louder
{
    // Look-ahead limiter: the gain drops before a peak arrives instead of clipping it.
    class Amplifier
    {
        const int LookAhead = AudioDevice.SampleRate / 200;
        const float Ceiling = 0.95f;
        const float ReleasePerFrame = 0.0002f;
        const float BoostRampPerFrame = 1.5f / AudioDevice.SampleRate;

        readonly float[] delayed = new float[LookAhead * 2];
        readonly float[] gains = new float[LookAhead];
        double gainSum = LookAhead;
        float envelope = 1;
        float currentBoost = 1;
        int position;
        int hold;

        public Amplifier()
        {
            for (int i = 0; i < LookAhead; i++) gains[i] = 1;
        }

        public void ResetBoost()
        {
            currentBoost = Math.Min(currentBoost, 1);
        }

        public void Process(float[] samples, int frames, float baseGain, float boost)
        {
            for (int i = 0; i < frames; i++)
            {
                currentBoost = Math.Min(boost, currentBoost + BoostRampPerFrame);
                float left = samples[2 * i] * baseGain * currentBoost;
                float right = samples[2 * i + 1] * baseGain * currentBoost;

                UpdateEnvelope(Math.Max(Math.Abs(left), Math.Abs(right)));
                gainSum += envelope - gains[position];
                gains[position] = envelope;
                float gain = (float)(gainSum / LookAhead);

                samples[2 * i] = Clamp(delayed[2 * position] * gain);
                samples[2 * i + 1] = Clamp(delayed[2 * position + 1] * gain);
                delayed[2 * position] = left;
                delayed[2 * position + 1] = right;
                position = (position + 1) % LookAhead;
            }
        }

        void UpdateEnvelope(float peak)
        {
            float target = peak > Ceiling ? Ceiling / peak : 1;
            if (target <= envelope)
            {
                envelope = target;
                hold = LookAhead;
            }
            else if (hold > 0) hold--;
            else envelope += (1 - envelope) * ReleasePerFrame;
        }

        static float Clamp(float sample)
        {
            return Math.Max(-1, Math.Min(1, sample));
        }
    }
}
