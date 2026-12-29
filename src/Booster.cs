using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Louder
{
    class Booster : IDisposable
    {
        const float DirectVolume = 0.02f;
        const float MaxCapturedPeak = DirectVolume * 2.5f;
        const float SilencePeak = 1e-5f;
        const float SuspiciousJump = 8;
        const float PeakDecay = 0.97f;
        const int SilentBufferFlag = 2;
        const int FramesPerMillisecond = AudioDevice.SampleRate / 1000;
        const int PrebufferFrames = 20 * FramesPerMillisecond;
        const int MaxQueuedFrames = 80 * FramesPerMillisecond;

        readonly TargetApp target;
        readonly Thread supervisor;
        readonly ManualResetEvent quit = new ManualResetEvent(false);
        readonly AutoResetEvent recheck = new AutoResetEvent(false);

        Thread worker;
        int workerProcessId;
        string workerDeviceId;

        volatile bool stopWorker;
        volatile float boost = 1;
        volatile string status = "Starting...";

        // Output stays muted until the latest request to verify the direct volume is confirmed.
        volatile int requestedCheck;
        volatile int confirmedCheck = -1;

        public Booster(TargetApp target)
        {
            this.target = target;
            supervisor = StartThread(Supervise, ThreadPriority.Normal);
        }

        public float Boost
        {
            set { boost = value; }
        }

        public string Status
        {
            get { return status; }
        }

        public void Dispose()
        {
            quit.Set();
            supervisor.Join();
        }

        void Supervise()
        {
            var signals = new WaitHandle[] { quit, recheck };
            do
            {
                try
                {
                    Refresh();
                }
                catch (Exception error)
                {
                    confirmedCheck = -1;
                    status = "Error: " + error.Message;
                }
            }
            while (WaitHandle.WaitAny(signals, 1000) != 0);

            StopWorker();
            RestoreDirectVolume();
        }

        void Refresh()
        {
            int request = requestedCheck;
            int? processId = target.FindRootProcessId();
            string deviceId = AudioDevice.DefaultOutputId;

            if (worker != null && (!worker.IsAlive || processId != workerProcessId || deviceId != workerDeviceId)) StopWorker();

            if (processId == null)
            {
                status = target.Name + " is not running";
                return;
            }

            bool changed;
            if (target.SetChannelVolume(DirectVolume, out changed) == 0)
            {
                status = "Play something in " + target.Name;
                return;
            }
            if (changed)
            {
                confirmedCheck = -1;
                Thread.Sleep(100); // Let audio captured at the previous volume drain.
            }
            confirmedCheck = request;

            status = "Active";
            if (worker == null) StartWorker(processId.Value, deviceId);
        }

        void StartWorker(int processId, string deviceId)
        {
            workerProcessId = processId;
            workerDeviceId = deviceId;
            stopWorker = false;
            worker = StartThread(() => ProcessAudio(processId), ThreadPriority.Highest);
        }

        void StopWorker()
        {
            if (worker == null) return;
            stopWorker = true;
            worker.Join();
            worker = null;
        }

        void RestoreDirectVolume()
        {
            try
            {
                bool changed;
                target.SetChannelVolume(1, out changed);
            }
            catch (COMException)
            {
                // No output device is available.
            }
        }

        void ProcessAudio(int processId)
        {
            IAudioClient input = null;
            IAudioClient output = null;
            try
            {
                using (var dataReady = new AutoResetEvent(false))
                {
                    input = AudioDevice.OpenProcessLoopback(processId, dataReady);
                    output = AudioDevice.OpenOutput();
                    output.Start();
                    input.Start();
                    Relay(input, output, dataReady);
                    output.Stop();
                    input.Stop();
                }
            }
            catch (Exception error)
            {
                status = "Error: " + error.Message;
                RestoreDirectVolume();
            }
            finally
            {
                if (output != null) Marshal.ReleaseComObject(output);
                if (input != null) Marshal.ReleaseComObject(input);
            }
        }

        void Relay(IAudioClient input, IAudioClient output, WaitHandle dataReady)
        {
            var capture = AudioDevice.GetService<IAudioCaptureClient>(input);
            var render = AudioDevice.GetService<IAudioRenderClient>(output);
            var amplifier = new Amplifier();
            var samples = new float[0];
            float recentPeak = 0;

            while (!stopWorker)
            {
                dataReady.WaitOne(200);
                int frames;
                while ((frames = Read(capture, ref samples)) > 0)
                {
                    float peak = Peak(samples, frames);
                    if (confirmedCheck == requestedCheck && IsSuspicious(peak, recentPeak))
                    {
                        requestedCheck++;
                        recheck.Set();
                    }

                    if (confirmedCheck == requestedCheck)
                    {
                        recentPeak = Math.Max(peak, recentPeak * PeakDecay);
                    }
                    else
                    {
                        recentPeak = peak <= 1 ? peak : 1;
                        Array.Clear(samples, 0, frames * AudioDevice.Channels);
                        amplifier.ResetBoost();
                    }

                    amplifier.Process(samples, frames, 1 / DirectVolume, boost);
                    Write(output, render, samples, frames);
                }
            }
        }

        // An impossible level, NaN or sudden jump may mean that the direct volume was reset.
        static bool IsSuspicious(float peak, float recentPeak)
        {
            return !(peak <= MaxCapturedPeak) || (peak > SilencePeak && peak > recentPeak * SuspiciousJump);
        }

        static float Peak(float[] samples, int frames)
        {
            float peak = 0;
            for (int i = 0; i < frames * AudioDevice.Channels; i++) peak = Math.Max(peak, Math.Abs(samples[i]));
            return peak;
        }

        static int Read(IAudioCaptureClient capture, ref float[] samples)
        {
            int frames;
            capture.GetNextPacketSize(out frames);
            if (frames == 0) return 0;

            IntPtr data;
            int flags;
            capture.GetBuffer(out data, out frames, out flags, IntPtr.Zero, IntPtr.Zero);
            int length = frames * AudioDevice.Channels;
            if (samples.Length < length) samples = new float[length];
            if ((flags & SilentBufferFlag) != 0) Array.Clear(samples, 0, length);
            else Marshal.Copy(data, samples, 0, length);
            capture.ReleaseBuffer(frames);
            return frames;
        }

        static void Write(IAudioClient output, IAudioRenderClient render, float[] samples, int frames)
        {
            int queued;
            IntPtr data;
            output.GetCurrentPadding(out queued);
            if (queued > MaxQueuedFrames) return;
            if (queued == 0)
            {
                render.GetBuffer(PrebufferFrames, out data);
                render.ReleaseBuffer(PrebufferFrames, SilentBufferFlag);
            }
            render.GetBuffer(frames, out data);
            Marshal.Copy(samples, 0, data, frames * AudioDevice.Channels);
            render.ReleaseBuffer(frames, 0);
        }

        static Thread StartThread(ThreadStart action, ThreadPriority priority)
        {
            var thread = new Thread(action) { IsBackground = true, Priority = priority };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            return thread;
        }
    }
}
