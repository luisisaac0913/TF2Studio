using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TF2Studio.HUD.Services;

/// <summary>
/// Transcodifica archivos de audio (.wav o .mp3 con otra frecuencia) hacia MP3 MPEG-1 Layer III a 44100 Hz
/// usando Media Foundation nativo de Windows (mfplat.dll, mfreadwrite.dll, mf.dll) sin paquetes NuGet.
/// </summary>
internal static class WindowsMediaFoundationMp3Converter
{
    private const uint MfVersion = 0x00020070;
    private const uint MfSourceReaderAllStreams = 0xFFFFFFFE;
    private const uint MfSourceReaderFirstAudioStream = 0xFFFFFFFD;
    private const uint MfSourceReaderEndOfStream = 0x00000002;
    private const uint MftEnumFlagAll = 0x0000003F;

    private static readonly Guid MfMediaTypeAudio = new("73647561-0000-0010-8000-00AA00389B71");
    private static readonly Guid MfAudioFormatPcm = new("00000001-0000-0010-8000-00AA00389B71");
    private static readonly Guid MfAudioFormatMp3 = new("00000055-0000-0010-8000-00AA00389B71");
    private static readonly Guid MfMtMajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    private static readonly Guid MfMtSubtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    private static readonly Guid MfMtAudioNumChannels = new("37e48bf5-645e-4c5b-89de-ada9e29b696a");
    private static readonly Guid MfMtAudioSamplesPerSecond = new("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
    private static readonly Guid MfMtAudioAvgBytesPerSecond = new("1aab75c8-cff5-4f7e-b6c1-51f46745671e");
    private static readonly Guid MfMtAudioBlockAlignment = new("322de230-9eeb-43bd-ab7a-ff412251541d");
    private static readonly Guid MfMtAudioBitsPerSample = new("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");

    [SupportedOSPlatform("windows")]
    public static bool TryTranscodeTo44100Mp3Bytes(string sourceFilePath, out byte[] mp3Bytes)
    {
        mp3Bytes = [];
        if (!OperatingSystem.IsWindows() ||
            string.IsNullOrWhiteSpace(sourceFilePath) ||
            !File.Exists(sourceFilePath))
        {
            return false;
        }

        var tempDir = Path.Combine(Path.GetTempPath(), $"tf2studio_mp3_{Guid.NewGuid():N}");
        var tempOutPath = Path.Combine(tempDir, "converted.mp3");
        Directory.CreateDirectory(tempDir);

        try
        {
            TranscodeToMp3FileWindows(sourceFilePath, tempOutPath);
            if (!File.Exists(tempOutPath))
            {
                return false;
            }

            var candidate = File.ReadAllBytes(tempOutPath);
            var inspection = StartupAndMusicService.InspectMp3Bytes(candidate);
            if (!inspection.IsValidMp3 || inspection.SampleRate != StartupAndMusicService.RequiredTf2Mp3SampleRate)
            {
                return false;
            }

            mp3Bytes = candidate;
            return true;
        }
        catch
        {
            mp3Bytes = [];
            return false;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
            catch
            {
                // Ignorar error al limpiar carpeta temporal.
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private static void TranscodeToMp3FileWindows(string sourcePath, string destinationMp3Path)
    {
        Marshal.ThrowExceptionForHR(NativeMethods.MFStartup(MfVersion, 0));

        IMFCollection? availableTypes = null;
        IMFMediaType? pcmRequestType = null;
        IMFMediaType? readerCurrentType = null;
        IMFSourceReader? reader = null;
        IMFSinkWriter? writer = null;

        try
        {
            var mp3Subtype = MfAudioFormatMp3;
            Marshal.ThrowExceptionForHR(NativeMethods.MFTranscodeGetAudioOutputAvailableTypes(
                ref mp3Subtype,
                MftEnumFlagAll,
                IntPtr.Zero,
                out availableTypes));

            availableTypes.GetElementCount(out var typeCount);
            IMFMediaType? chosenMp3Type = null;
            var kCh = MfMtAudioNumChannels;
            var kSr = MfMtAudioSamplesPerSecond;

            for (uint i = 0; i < typeCount; i++)
            {
                availableTypes.GetElement(i, out var obj);
                if (obj is not IMFMediaType candidateType)
                {
                    continue;
                }

                if (candidateType.GetUINT32(ref kCh, out var ch) == 0 && ch == 2 &&
                    candidateType.GetUINT32(ref kSr, out var sr) == 0 && sr == StartupAndMusicService.RequiredTf2Mp3SampleRate)
                {
                    if (chosenMp3Type is not null)
                    {
                        Marshal.ReleaseComObject(chosenMp3Type);
                    }

                    chosenMp3Type = candidateType;
                }
                else
                {
                    Marshal.ReleaseComObject(candidateType);
                }
            }

            if (chosenMp3Type is null)
            {
                throw new InvalidOperationException("No se encontró un perfil MP3 44100 Hz estéreo en Media Foundation.");
            }

            try
            {
                Marshal.ThrowExceptionForHR(NativeMethods.MFCreateSourceReaderFromURL(
                    Path.GetFullPath(sourcePath),
                    IntPtr.Zero,
                    out reader));

                reader.SetStreamSelection(MfSourceReaderAllStreams, false);
                reader.SetStreamSelection(MfSourceReaderFirstAudioStream, true);

                Marshal.ThrowExceptionForHR(NativeMethods.MFCreateMediaType(out pcmRequestType));
                var major = MfMediaTypeAudio;
                var pcmSubtype = MfAudioFormatPcm;
                var kMajor = MfMtMajorType;
                var kSub = MfMtSubtype;
                var kBits = MfMtAudioBitsPerSample;
                var kAlign = MfMtAudioBlockAlignment;
                var kAvg = MfMtAudioAvgBytesPerSecond;

                Marshal.ThrowExceptionForHR(pcmRequestType.SetGUID(ref kMajor, ref major));
                Marshal.ThrowExceptionForHR(pcmRequestType.SetGUID(ref kSub, ref pcmSubtype));
                Marshal.ThrowExceptionForHR(pcmRequestType.SetUINT32(ref kCh, 2));
                Marshal.ThrowExceptionForHR(pcmRequestType.SetUINT32(ref kSr, StartupAndMusicService.RequiredTf2Mp3SampleRate));
                Marshal.ThrowExceptionForHR(pcmRequestType.SetUINT32(ref kBits, 16));
                Marshal.ThrowExceptionForHR(pcmRequestType.SetUINT32(ref kAlign, 4));
                Marshal.ThrowExceptionForHR(pcmRequestType.SetUINT32(ref kAvg, StartupAndMusicService.RequiredTf2Mp3SampleRate * 4));

                Marshal.ThrowExceptionForHR(reader.SetCurrentMediaType(
                    MfSourceReaderFirstAudioStream,
                    IntPtr.Zero,
                    pcmRequestType));
                Marshal.ThrowExceptionForHR(reader.GetCurrentMediaType(
                    MfSourceReaderFirstAudioStream,
                    out readerCurrentType));

                Marshal.ThrowExceptionForHR(NativeMethods.MFCreateSinkWriterFromURL(
                    Path.GetFullPath(destinationMp3Path),
                    IntPtr.Zero,
                    IntPtr.Zero,
                    out writer));

                Marshal.ThrowExceptionForHR(writer.AddStream(chosenMp3Type, out var streamIndex));
                Marshal.ThrowExceptionForHR(writer.SetInputMediaType(streamIndex, readerCurrentType, IntPtr.Zero));
                Marshal.ThrowExceptionForHR(writer.BeginWriting());

                while (true)
                {
                    reader.ReadSample(
                        MfSourceReaderFirstAudioStream,
                        0,
                        out _,
                        out var flags,
                        out _,
                        out var samplePtr);

                    if (samplePtr != IntPtr.Zero)
                    {
                        try
                        {
                            Marshal.ThrowExceptionForHR(writer.WriteSample(streamIndex, samplePtr));
                        }
                        finally
                        {
                            Marshal.Release(samplePtr);
                        }
                    }

                    if ((flags & MfSourceReaderEndOfStream) != 0)
                    {
                        break;
                    }
                }

                Marshal.ThrowExceptionForHR(writer.FinalizeWriting());
            }
            finally
            {
                if (chosenMp3Type is not null)
                {
                    Marshal.ReleaseComObject(chosenMp3Type);
                }
            }
        }
        finally
        {
            if (writer is not null) Marshal.FinalReleaseComObject(writer);
            if (reader is not null) Marshal.FinalReleaseComObject(reader);
            if (readerCurrentType is not null) Marshal.ReleaseComObject(readerCurrentType);
            if (pcmRequestType is not null) Marshal.ReleaseComObject(pcmRequestType);
            if (availableTypes is not null) Marshal.ReleaseComObject(availableTypes);
            NativeMethods.MFShutdown();
        }
    }

    private static class NativeMethods
    {
        [DllImport("mfplat.dll", ExactSpelling = true)]
        public static extern int MFStartup(uint version, uint dwFlags);

        [DllImport("mfplat.dll", ExactSpelling = true)]
        public static extern int MFShutdown();

        [DllImport("mfplat.dll", ExactSpelling = true)]
        public static extern int MFCreateMediaType(out IMFMediaType ppMFType);

        [DllImport("mfreadwrite.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        public static extern int MFCreateSourceReaderFromURL(string pwszURL, IntPtr pAttributes, out IMFSourceReader ppSourceReader);

        [DllImport("mfreadwrite.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        public static extern int MFCreateSinkWriterFromURL(string pwszOutputURL, IntPtr pByteStream, IntPtr pAttributes, out IMFSinkWriter ppSinkWriter);

        [DllImport("mf.dll", ExactSpelling = true)]
        public static extern int MFTranscodeGetAudioOutputAvailableTypes(
            ref Guid guidSubType,
            uint dwMFTFlags,
            IntPtr pCodecConfig,
            out IMFCollection ppAvailableTypes);
    }

    [ComImport, Guid("5bc8a76b-869a-46a3-9b03-fa218a66aebe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFCollection
    {
        void GetElementCount(out uint pcElements);
        void GetElement(uint dwElementIndex, [MarshalAs(UnmanagedType.IUnknown)] out object ppUnkElement);
    }

    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFMediaType
    {
        void GetItem(); void GetItemType(); void CompareItem(); void Compare();
        [PreserveSig] int GetUINT32(ref Guid guidKey, out uint punValue);
        void GetUINT64(); void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString();
        void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown();
        void SetItem(); void DeleteItem(); void DeleteAllItems();
        [PreserveSig] int SetUINT32(ref Guid guidKey, uint unValue);
        void SetUINT64(); void SetDouble();
        [PreserveSig] int SetGUID(ref Guid guidKey, ref Guid guidValue);
        void SetString(); void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore();
        void GetCount(); void GetItemByIndex(); void CopyAllItems();
        void GetMajorType(); void IsCompressedFormat(); void IsEqual(); void GetRepresentation(); void FreeRepresentation();
    }

    [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSourceReader
    {
        void GetStreamSelection(uint dwStreamIndex, out bool pfSelected);
        void SetStreamSelection(uint dwStreamIndex, bool fSelected);
        void GetNativeMediaType(uint dwStreamIndex, uint dwMediaTypeIndex, out IMFMediaType ppMediaType);
        [PreserveSig] int GetCurrentMediaType(uint dwStreamIndex, out IMFMediaType ppMediaType);
        [PreserveSig] int SetCurrentMediaType(uint dwStreamIndex, IntPtr pdwReserved, IMFMediaType pMediaType);
        void SetCurrentPosition();
        void ReadSample(uint dwStreamIndex, uint dwControlFlags, out uint pdwActualStreamIndex, out uint pdwStreamFlags, out long pllTimestamp, out IntPtr ppSample);
        void Flush(uint dwStreamIndex);
        void GetServiceForStream();
        void GetPresentationAttribute();
    }

    [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSinkWriter
    {
        [PreserveSig] int AddStream(IMFMediaType pTargetMediaType, out uint pdwStreamIndex);
        [PreserveSig] int SetInputMediaType(uint dwStreamIndex, IMFMediaType pInputMediaType, IntPtr pEncodingParameters);
        [PreserveSig] int BeginWriting();
        [PreserveSig] int WriteSample(uint dwStreamIndex, IntPtr pSample);
        void SendStreamTick(); void PlaceMarker(); void NotifyEndOfSegment(); void Flush(uint dwStreamIndex);
        [PreserveSig] int FinalizeWriting();
        void GetServiceForStream(); void GetStatistics();
    }
}

