using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Louder
{
    static class AudioDevice
    {
        public const int SampleRate = 48000;
        public const int Channels = 2;

        const int RenderFlow = 0;
        const int MultimediaRole = 1;
        const int AllContexts = 23;
        const int SharedMode = 0;
        const uint LoopbackFlag = 0x00020000;
        const uint EventCallbackFlag = 0x00040000;
        const uint HighQualityResamplerFlag = 0x08000000;
        const uint AutoConvertFlag = 0x80000000;
        const long OneMillisecond = 10000;

        const string ProcessLoopbackPath = @"VAD\Process_Loopback";
        const int ProcessLoopbackType = 1;
        const int IncludeProcessTree = 0;
        const ushort BlobType = 65;

        public static string DefaultOutputId
        {
            get
            {
                string id;
                DefaultOutput().GetId(out id);
                return id;
            }
        }

        public static T ActivateOnDefaultOutput<T>()
        {
            Guid iid = typeof(T).GUID;
            object instance;
            DefaultOutput().Activate(ref iid, AllContexts, IntPtr.Zero, out instance);
            return (T)instance;
        }

        public static T GetService<T>(IAudioClient client)
        {
            Guid iid = typeof(T).GUID;
            object service;
            client.GetService(ref iid, out service);
            return (T)service;
        }

        public static IAudioClient OpenOutput()
        {
            var client = ActivateOnDefaultOutput<IAudioClient>();
            WaveFormat format = StereoFloat();
            client.Initialize(SharedMode, AutoConvertFlag | HighQualityResamplerFlag, 200 * OneMillisecond, 0, ref format, IntPtr.Zero);
            return client;
        }

        public static IAudioClient OpenProcessLoopback(int processId, WaitHandle dataReady)
        {
            IAudioClient client = ActivateProcessLoopback(processId);
            WaveFormat format = StereoFloat();
            client.Initialize(SharedMode, LoopbackFlag | EventCallbackFlag | AutoConvertFlag, 20 * OneMillisecond, 0, ref format, IntPtr.Zero);
            client.SetEventHandle(dataReady.SafeWaitHandle.DangerousGetHandle());
            return client;
        }

        static IMMDevice DefaultOutput()
        {
            IMMDevice device;
            ((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(RenderFlow, MultimediaRole, out device);
            return device;
        }

        static IAudioClient ActivateProcessLoopback(int processId)
        {
            var activation = new ProcessLoopbackActivation
            {
                ActivationType = ProcessLoopbackType,
                TargetProcessId = processId,
                LoopbackMode = IncludeProcessTree
            };
            int size = Marshal.SizeOf(activation);
            IntPtr memory = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(activation, memory, false);
                var parameters = new BlobPropVariant { Type = BlobType, Size = size, Data = memory };
                Guid iid = typeof(IAudioClient).GUID;
                var handler = new CompletionHandler();
                IActivateAudioInterfaceAsyncOperation operation;
                ActivateAudioInterfaceAsync(ProcessLoopbackPath, ref iid, ref parameters, handler, out operation);
                if (!handler.Completed.WaitOne(5000)) throw new TimeoutException("Audio capture did not start.");

                int result;
                object client;
                operation.GetActivateResult(out result, out client);
                Marshal.ThrowExceptionForHR(result);
                return (IAudioClient)client;
            }
            finally
            {
                Marshal.FreeHGlobal(memory);
            }
        }

        static WaveFormat StereoFloat()
        {
            const int blockAlign = Channels * sizeof(float);
            return new WaveFormat
            {
                FormatTag = 3,
                Channels = Channels,
                SampleRate = SampleRate,
                BytesPerSecond = SampleRate * blockAlign,
                BlockAlign = blockAlign,
                BitsPerSample = 8 * sizeof(float)
            };
        }

        [DllImport("Mmdevapi.dll", ExactSpelling = true, PreserveSig = false)]
        static extern void ActivateAudioInterfaceAsync(
            [MarshalAs(UnmanagedType.LPWStr)] string path,
            ref Guid iid,
            ref BlobPropVariant parameters,
            IActivateAudioInterfaceCompletionHandler handler,
            out IActivateAudioInterfaceAsyncOperation operation);

        // Windows rejects completion handlers that are not marked as agile.
        class CompletionHandler : IActivateAudioInterfaceCompletionHandler, IAgileObject
        {
            public readonly ManualResetEvent Completed = new ManualResetEvent(false);

            public void ActivateCompleted(IActivateAudioInterfaceAsyncOperation operation)
            {
                Completed.Set();
            }
        }
    }
}
