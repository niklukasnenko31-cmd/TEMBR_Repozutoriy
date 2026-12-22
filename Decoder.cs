using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Tembr
{
    /// <summary>
    /// Читання звукових файлів: WAV — сам, MP3 / M4A / AAC / WMA / FLAC — через вбудований у Windows Media Foundation.
    /// Сторонні бібліотеки не потрібні.
    /// </summary>
    static class AudioFile
    {
        public static readonly string[] Extensions = { ".wav", ".mp3", ".m4a", ".aac", ".wma", ".flac" };
        public const string Filter = "Звукові файли|*.wav;*.mp3;*.m4a;*.aac;*.wma;*.flac|Усі файли|*.*";

        public static bool Supported(string path) => Array.IndexOf(Extensions, Path.GetExtension(path).ToLowerInvariant()) >= 0;

        public static float[] Load(string path, int targetSr)
        {
            if (Path.GetExtension(path).ToLowerInvariant() == ".wav")
            {
                try { return Wav.Load(path, targetSr); }
                catch { /* незвичний WAV — хай спробує Media Foundation */ }
            }
            return MediaFoundation.Decode(path, targetSr);
        }
    }

    static class MediaFoundation
    {
        static bool started;
        static readonly object gate = new object();

        static Guid MF_MT_MAJOR_TYPE = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        static Guid MF_MT_SUBTYPE = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        static Guid MF_MT_AUDIO_NUM_CHANNELS = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a");
        static Guid MF_MT_AUDIO_SAMPLES_PER_SECOND = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
        static Guid MFMediaType_Audio = new Guid("73647561-0000-0010-8000-00AA00389B71");
        static Guid MFAudioFormat_Float = new Guid("00000003-0000-0010-8000-00AA00389B71");
        const int FIRST_AUDIO_STREAM = unchecked((int)0xFFFFFFFD);
        const int ALL_STREAMS = unchecked((int)0xFFFFFFFE);
        const int ENDOFSTREAM = 0x2;

        [DllImport("mfplat.dll", ExactSpelling = true)] static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll", ExactSpelling = true)] static extern int MFCreateMediaType(out IMFMediaType type);
        [DllImport("mfreadwrite.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        static extern int MFCreateSourceReaderFromURL(string url, IntPtr attributes, out IMFSourceReader reader);

        public static float[] Decode(string path, int targetSr)
        {
            lock (gate)
            {
                if (!started)
                {
                    Check(MFStartup(0x00020070, 0), "Media Foundation недоступний");
                    started = true;
                }
            }
            IMFSourceReader reader = null; IMFMediaType want = null, got = null;
            try
            {
                Check(MFCreateSourceReaderFromURL(path, IntPtr.Zero, out reader), "Windows не вміє відкрити цей файл");
                Check(reader.SetStreamSelection(ALL_STREAMS, false), "файл");
                Check(reader.SetStreamSelection(FIRST_AUDIO_STREAM, true), "у файлі немає звуку");
                Check(MFCreateMediaType(out want), "Media Foundation");
                Check(want.SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio), "Media Foundation");
                Check(want.SetGUID(MF_MT_SUBTYPE, MFAudioFormat_Float), "Media Foundation");
                Check(reader.SetCurrentMediaType(FIRST_AUDIO_STREAM, IntPtr.Zero, want), "цей формат не перетворюється у звук");
                Check(reader.GetCurrentMediaType(FIRST_AUDIO_STREAM, out got), "Media Foundation");
                int ch, sr;
                Check(got.GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, out ch), "Media Foundation");
                Check(got.GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, out sr), "Media Foundation");
                if (ch < 1) ch = 1;

                var ms = new MemoryStream();
                while (true)
                {
                    int actual, flags; long ts; IMFSample sample;
                    Check(reader.ReadSample(FIRST_AUDIO_STREAM, 0, out actual, out flags, out ts, out sample), "помилка читання");
                    if (sample != null)
                    {
                        IMFMediaBuffer buf = null;
                        try
                        {
                            Check(sample.ConvertToContiguousBuffer(out buf), "помилка читання");
                            IntPtr p; int max, len;
                            Check(buf.Lock(out p, out max, out len), "помилка читання");
                            var bytes = new byte[len];
                            Marshal.Copy(p, bytes, 0, len);
                            buf.Unlock();
                            ms.Write(bytes, 0, len);
                        }
                        finally
                        {
                            if (buf != null) Marshal.ReleaseComObject(buf);
                            Marshal.ReleaseComObject(sample);
                        }
                    }
                    if ((flags & ENDOFSTREAM) != 0) break;
                    if (ms.Length > 48000L * 8 * 60 * 10) throw new Exception("файл задовгий (понад 10 хвилин)");
                }
                var raw = ms.ToArray();
                int frames = raw.Length / 4 / ch;
                var mono = new float[frames];
                for (int f = 0; f < frames; f++)
                {
                    float s = 0;
                    for (int c = 0; c < ch; c++) s += BitConverter.ToSingle(raw, (f * ch + c) * 4);
                    mono[f] = s / ch;
                }
                return Wav.Resample(mono, sr, targetSr);
            }
            finally
            {
                if (got != null) Marshal.ReleaseComObject(got);
                if (want != null) Marshal.ReleaseComObject(want);
                if (reader != null) Marshal.ReleaseComObject(reader);
            }
        }

        static void Check(int hr, string what)
        {
            if (hr < 0) throw new Exception(what + " (код 0x" + hr.ToString("X8") + ")");
        }

        [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFAttributes
        {
            [PreserveSig] int GetItem([In] ref Guid key, IntPtr value);
            [PreserveSig] int GetItemType([In] ref Guid key, out int type);
            [PreserveSig] int CompareItem([In] ref Guid key, IntPtr value, [MarshalAs(UnmanagedType.Bool)] out bool result);
            [PreserveSig] int Compare(IMFAttributes other, int type, [MarshalAs(UnmanagedType.Bool)] out bool result);
            [PreserveSig] int GetUINT32([In] ref Guid key, out int value);
            [PreserveSig] int GetUINT64([In] ref Guid key, out long value);
            [PreserveSig] int GetDouble([In] ref Guid key, out double value);
            [PreserveSig] int GetGUID([In] ref Guid key, out Guid value);
            [PreserveSig] int GetStringLength([In] ref Guid key, out int length);
            [PreserveSig] int GetString([In] ref Guid key, IntPtr value, int size, out int length);
            [PreserveSig] int GetAllocatedString([In] ref Guid key, out IntPtr value, out int length);
            [PreserveSig] int GetBlobSize([In] ref Guid key, out int size);
            [PreserveSig] int GetBlob([In] ref Guid key, IntPtr buf, int size, out int blobSize);
            [PreserveSig] int GetAllocatedBlob([In] ref Guid key, out IntPtr buf, out int size);
            [PreserveSig] int GetUnknown([In] ref Guid key, [In] ref Guid riid, out IntPtr ppv);
            [PreserveSig] int SetItem([In] ref Guid key, IntPtr value);
            [PreserveSig] int DeleteItem([In] ref Guid key);
            [PreserveSig] int DeleteAllItems();
            [PreserveSig] int SetUINT32([In] ref Guid key, int value);
            [PreserveSig] int SetUINT64([In] ref Guid key, long value);
            [PreserveSig] int SetDouble([In] ref Guid key, double value);
            [PreserveSig] int SetGUID([In] ref Guid key, [In] ref Guid value);
            [PreserveSig] int SetString([In] ref Guid key, [MarshalAs(UnmanagedType.LPWStr)] string value);
            [PreserveSig] int SetBlob([In] ref Guid key, IntPtr buf, int size);
            [PreserveSig] int SetUnknown([In] ref Guid key, [MarshalAs(UnmanagedType.IUnknown)] object unk);
            [PreserveSig] int LockStore();
            [PreserveSig] int UnlockStore();
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetItemByIndex(int index, out Guid key, IntPtr value);
            [PreserveSig] int CopyAllItems(IMFAttributes dest);
        }

        [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaType
        {
            // IMFAttributes
            [PreserveSig] int GetItem([In] ref Guid key, IntPtr value);
            [PreserveSig] int GetItemType([In] ref Guid key, out int type);
            [PreserveSig] int CompareItem([In] ref Guid key, IntPtr value, [MarshalAs(UnmanagedType.Bool)] out bool result);
            [PreserveSig] int Compare(IMFAttributes other, int type, [MarshalAs(UnmanagedType.Bool)] out bool result);
            [PreserveSig] int GetUINT32([In] ref Guid key, out int value);
            [PreserveSig] int GetUINT64([In] ref Guid key, out long value);
            [PreserveSig] int GetDouble([In] ref Guid key, out double value);
            [PreserveSig] int GetGUID([In] ref Guid key, out Guid value);
            [PreserveSig] int GetStringLength([In] ref Guid key, out int length);
            [PreserveSig] int GetString([In] ref Guid key, IntPtr value, int size, out int length);
            [PreserveSig] int GetAllocatedString([In] ref Guid key, out IntPtr value, out int length);
            [PreserveSig] int GetBlobSize([In] ref Guid key, out int size);
            [PreserveSig] int GetBlob([In] ref Guid key, IntPtr buf, int size, out int blobSize);
            [PreserveSig] int GetAllocatedBlob([In] ref Guid key, out IntPtr buf, out int size);
            [PreserveSig] int GetUnknown([In] ref Guid key, [In] ref Guid riid, out IntPtr ppv);
            [PreserveSig] int SetItem([In] ref Guid key, IntPtr value);
            [PreserveSig] int DeleteItem([In] ref Guid key);
            [PreserveSig] int DeleteAllItems();
            [PreserveSig] int SetUINT32([In] ref Guid key, int value);
            [PreserveSig] int SetUINT64([In] ref Guid key, long value);
            [PreserveSig] int SetDouble([In] ref Guid key, double value);
            [PreserveSig] int SetGUID([In] ref Guid key, [In] ref Guid value);
            [PreserveSig] int SetString([In] ref Guid key, [MarshalAs(UnmanagedType.LPWStr)] string value);
            [PreserveSig] int SetBlob([In] ref Guid key, IntPtr buf, int size);
            [PreserveSig] int SetUnknown([In] ref Guid key, [MarshalAs(UnmanagedType.IUnknown)] object unk);
            [PreserveSig] int LockStore();
            [PreserveSig] int UnlockStore();
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetItemByIndex(int index, out Guid key, IntPtr value);
            [PreserveSig] int CopyAllItems(IMFAttributes dest);
            // IMFMediaType
            [PreserveSig] int GetMajorType(out Guid major);
            [PreserveSig] int IsCompressedFormat([MarshalAs(UnmanagedType.Bool)] out bool compressed);
            [PreserveSig] int IsEqual(IMFMediaType other, out int flags);
            [PreserveSig] int GetRepresentation(Guid rep, out IntPtr ptr);
            [PreserveSig] int FreeRepresentation(Guid rep, IntPtr ptr);
        }

        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSample
        {
            // IMFAttributes
            [PreserveSig] int GetItem([In] ref Guid key, IntPtr value);
            [PreserveSig] int GetItemType([In] ref Guid key, out int type);
            [PreserveSig] int CompareItem([In] ref Guid key, IntPtr value, [MarshalAs(UnmanagedType.Bool)] out bool result);
            [PreserveSig] int Compare(IMFAttributes other, int type, [MarshalAs(UnmanagedType.Bool)] out bool result);
            [PreserveSig] int GetUINT32([In] ref Guid key, out int value);
            [PreserveSig] int GetUINT64([In] ref Guid key, out long value);
            [PreserveSig] int GetDouble([In] ref Guid key, out double value);
            [PreserveSig] int GetGUID([In] ref Guid key, out Guid value);
            [PreserveSig] int GetStringLength([In] ref Guid key, out int length);
            [PreserveSig] int GetString([In] ref Guid key, IntPtr value, int size, out int length);
            [PreserveSig] int GetAllocatedString([In] ref Guid key, out IntPtr value, out int length);
            [PreserveSig] int GetBlobSize([In] ref Guid key, out int size);
            [PreserveSig] int GetBlob([In] ref Guid key, IntPtr buf, int size, out int blobSize);
            [PreserveSig] int GetAllocatedBlob([In] ref Guid key, out IntPtr buf, out int size);
            [PreserveSig] int GetUnknown([In] ref Guid key, [In] ref Guid riid, out IntPtr ppv);
            [PreserveSig] int SetItem([In] ref Guid key, IntPtr value);
            [PreserveSig] int DeleteItem([In] ref Guid key);
            [PreserveSig] int DeleteAllItems();
            [PreserveSig] int SetUINT32([In] ref Guid key, int value);
            [PreserveSig] int SetUINT64([In] ref Guid key, long value);
            [PreserveSig] int SetDouble([In] ref Guid key, double value);
            [PreserveSig] int SetGUID([In] ref Guid key, [In] ref Guid value);
            [PreserveSig] int SetString([In] ref Guid key, [MarshalAs(UnmanagedType.LPWStr)] string value);
            [PreserveSig] int SetBlob([In] ref Guid key, IntPtr buf, int size);
            [PreserveSig] int SetUnknown([In] ref Guid key, [MarshalAs(UnmanagedType.IUnknown)] object unk);
            [PreserveSig] int LockStore();
            [PreserveSig] int UnlockStore();
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetItemByIndex(int index, out Guid key, IntPtr value);
            [PreserveSig] int CopyAllItems(IMFAttributes dest);
            // IMFSample
            [PreserveSig] int GetSampleFlags(out int flags);
            [PreserveSig] int SetSampleFlags(int flags);
            [PreserveSig] int GetSampleTime(out long time);
            [PreserveSig] int SetSampleTime(long time);
            [PreserveSig] int GetSampleDuration(out long duration);
            [PreserveSig] int SetSampleDuration(long duration);
            [PreserveSig] int GetBufferCount(out int count);
            [PreserveSig] int GetBufferByIndex(int index, out IMFMediaBuffer buffer);
            [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer buffer);
            [PreserveSig] int AddBuffer(IMFMediaBuffer buffer);
            [PreserveSig] int RemoveBufferByIndex(int index);
            [PreserveSig] int RemoveAllBuffers();
            [PreserveSig] int GetTotalLength(out int length);
            [PreserveSig] int CopyToBuffer(IMFMediaBuffer buffer);
        }

        [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaBuffer
        {
            [PreserveSig] int Lock(out IntPtr buffer, out int maxLength, out int currentLength);
            [PreserveSig] int Unlock();
            [PreserveSig] int GetCurrentLength(out int length);
            [PreserveSig] int SetCurrentLength(int length);
            [PreserveSig] int GetMaxLength(out int length);
        }

        [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSourceReader
        {
            [PreserveSig] int GetStreamSelection(int streamIndex, [MarshalAs(UnmanagedType.Bool)] out bool selected);
            [PreserveSig] int SetStreamSelection(int streamIndex, [MarshalAs(UnmanagedType.Bool)] bool selected);
            [PreserveSig] int GetNativeMediaType(int streamIndex, int typeIndex, out IMFMediaType type);
            [PreserveSig] int GetCurrentMediaType(int streamIndex, out IMFMediaType type);
            [PreserveSig] int SetCurrentMediaType(int streamIndex, IntPtr reserved, IMFMediaType type);
            [PreserveSig] int SetCurrentPosition([In] ref Guid timeFormat, IntPtr position);
            [PreserveSig] int ReadSample(int streamIndex, int controlFlags, out int actualStreamIndex, out int streamFlags, out long timestamp, out IMFSample sample);
            [PreserveSig] int Flush(int streamIndex);
            [PreserveSig] int GetServiceForStream(int streamIndex, [In] ref Guid service, [In] ref Guid riid, out IntPtr ppv);
            [PreserveSig] int GetPresentationAttribute(int streamIndex, [In] ref Guid attribute, IntPtr value);
        }
    }
}
