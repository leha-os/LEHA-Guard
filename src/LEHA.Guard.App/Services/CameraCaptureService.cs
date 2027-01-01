using System.Runtime.InteropServices;
using LEHA.Guard.Core.Models;
using LEHA.Guard.Core.Services;
using LEHA.Guard.Core.Storage;
using NAudio.Wave;
using OpenCvSharp;

namespace LEHA.Guard.App.Services;

public sealed class CameraCaptureService : IDisposable
{
    private readonly AppPaths _paths;
    private readonly StructuredLogger _logger;
    private readonly SemaphoreSlim _captureLock = new(1, 1);
    private DateTimeOffset _extendRecordingUntilUtc = DateTimeOffset.MinValue;
    private volatile bool _isRecording;
    private volatile bool _captureRequested;

    public CameraCaptureService(AppPaths paths, StructuredLogger logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public bool IsRecording => _isRecording;

    private static VideoCapture? OpenCamera(int index)
    {
        VideoCaptureAPIs[] backends = { VideoCaptureAPIs.MSMF, VideoCaptureAPIs.DSHOW, VideoCaptureAPIs.ANY };
        foreach (var api in backends)
        {
            VideoCapture? cap = null;
            try
            {
                cap = new VideoCapture(index, api);
                if (cap.IsOpened())
                {
                    return cap;
                }
                cap.Dispose();
            }
            catch
            {
                cap?.Dispose();
            }
        }
        return null;
    }

    public List<string> DetectAvailableCameras(int maxProbe = 4)
    {
        var cameras = new List<string>();
        for (int i = 0; i < maxProbe; i++)
        {
            using var cap = OpenCamera(i);
            if (cap is not null)
            {
                cameras.Add($"Camera {i}");
            }
        }
        return cameras;
    }

    public void ExtendActiveRecording(int extendSeconds)
    {
        if (_isRecording)
        {
            _extendRecordingUntilUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Max(5, extendSeconds));
        }
    }

    public async Task<EvidenceCaptureResult> CaptureEvidenceAsync(AppSettings settings, string triggerLabel, CancellationToken ct)
    {
        var result = new EvidenceCaptureResult();
        DateTime localNow = DateTime.Now;
        string datedDir = _paths.CreateDatedEvidenceDirectory(settings.EvidenceDirectory, localNow);
        string stamp = localNow.ToString("HH-mm-ss");
        string safeTrigger = string.Concat(triggerLabel.Where(char.IsLetterOrDigit)).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(safeTrigger)) safeTrigger = "event";

        // If already recording video, extend the active webcam recording instead of failing
        if (_isRecording)
        {
            ExtendActiveRecording(settings.VideoDurationSeconds);
            return result;
        }

        // Signal motion watch loop to immediately release the webcam and lock
        _captureRequested = true;
        bool lockAcquired = false;
        try
        {
            lockAcquired = await _captureLock.WaitAsync(TimeSpan.FromSeconds(5), ct);
            if (!lockAcquired)
            {
                result.ErrorMessage = "Webcam is currently busy.";
                _logger.Warn("CameraCapture", "Timed out waiting for webcam lock.");
                return result;
            }

            using var capture = OpenCamera(settings.CameraIndex);
            if (capture is null)
            {
                result.ErrorMessage = $"Unable to open webcam index {settings.CameraIndex}. Check Windows Camera Privacy settings.";
                _logger.Warn("CameraCapture", result.ErrorMessage);
                return result;
            }

            capture.Set(VideoCaptureProperties.FrameWidth, settings.CameraWidth);
            capture.Set(VideoCaptureProperties.FrameHeight, settings.CameraHeight);

            using var frame = new Mat();

            // Warm up camera sensor (auto-exposure / white balance) so photos are not black
            for (int wIdx = 0; wIdx < 4 && !ct.IsCancellationRequested; wIdx++)
            {
                capture.Read(frame);
                await Task.Delay(60, ct);
            }

            int burstCount = settings.CaptureMode == CaptureMode.VideoOnly ? 0 : Math.Clamp(settings.BurstPhotoCount, 1, 10);
            for (int i = 1; i <= burstCount && !ct.IsCancellationRequested; i++)
            {
                if (capture.Read(frame) && !frame.Empty())
                {
                    string jpgPath = Path.Combine(datedDir, $"{stamp}_{safeTrigger}_cam{i}.jpg");
                    Cv2.ImWrite(jpgPath, frame);
                    result.PhotoPaths.Add(jpgPath);
                }
                await Task.Delay(180, ct);
            }

            // Video recording with auto-extend while activity continues
            if (settings.CaptureMode != CaptureMode.PhotoOnly && settings.VideoDurationSeconds > 0 && !ct.IsCancellationRequested)
            {
                _isRecording = true;
                string mp4Path = Path.Combine(datedDir, $"{stamp}_{safeTrigger}_cam.mp4");
                int w = (int)capture.Get(VideoCaptureProperties.FrameWidth);
                int h = (int)capture.Get(VideoCaptureProperties.FrameHeight);
                if (w <= 0) w = settings.CameraWidth;
                if (h <= 0) h = settings.CameraHeight;

                WaveInEvent? waveIn = null;
                WaveFileWriter? waveWriter = null;
                string? wavPath = null;

                if (settings.EnableMicrophoneAudio)
                {
                    TryStartAudioCapture(datedDir, $"{stamp}_{safeTrigger}_audio.wav", out waveIn, out waveWriter, out wavPath);
                    result.AudioPath = wavPath;
                }

                try
                {
                    using var writer = new VideoWriter(mp4Path, FourCC.MP4V, 15.0, new OpenCvSharp.Size(w, h));
                    if (writer.IsOpened())
                    {
                        DateTimeOffset startUtc = DateTimeOffset.UtcNow;
                        DateTimeOffset hardMaxUtc = startUtc.AddSeconds(Math.Clamp(settings.MaxVideoDurationSeconds, settings.VideoDurationSeconds, 600));
                        _extendRecordingUntilUtc = startUtc.AddSeconds(settings.VideoDurationSeconds);

                        while (!ct.IsCancellationRequested &&
                               DateTimeOffset.UtcNow < _extendRecordingUntilUtc &&
                               DateTimeOffset.UtcNow < hardMaxUtc)
                        {
                            if (capture.Read(frame) && !frame.Empty())
                            {
                                if (frame.Width != w || frame.Height != h)
                                {
                                    using var resized = new Mat();
                                    Cv2.Resize(frame, resized, new OpenCvSharp.Size(w, h));
                                    writer.Write(resized);
                                }
                                else
                                {
                                    writer.Write(frame);
                                }
                            }
                            await Task.Delay(66, ct);
                        }
                        result.VideoPath = mp4Path;
                    }
                }
                finally
                {
                    _isRecording = false;
                    TryStopAudioCapture(waveIn, waveWriter);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when user stops protection during recording
        }
        catch (Exception ex)
        {
            _logger.Error("CameraCapture", "Webcam capture failed.", ex);
            result.ErrorMessage = ex.Message;
        }
        finally
        {
            _isRecording = false;
            _captureRequested = false;
            if (lockAcquired)
            {
                _captureLock.Release();
            }
        }

        return result;
    }

    public async Task RunMotionWatchLoopAsync(
        AppSettings settings,
        Action<double> onMotionDetected,
        CancellationToken ct)
    {
        byte[]? prevGray = null;
        int sampleW = 160;
        int sampleH = 120;
        var region = new NormalizedRegion(
            settings.MotionMaskLeft,
            settings.MotionMaskTop,
            settings.MotionMaskRight,
            settings.MotionMaskBottom);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (_isRecording || _captureRequested || !_captureLock.Wait(0))
                {
                    await Task.Delay(250, ct);
                    continue;
                }

                bool motionTriggered = false;
                try
                {
                    using var cap = OpenCamera(settings.CameraIndex);
                    if (cap is null)
                    {
                        await Task.Delay(3000, ct);
                        continue;
                    }

                    using var frame = new Mat();
                    using var gray = new Mat();
                    using var small = new Mat();

                    while (!ct.IsCancellationRequested && !_isRecording && !_captureRequested)
                    {
                        if (cap.Read(frame) && !frame.Empty())
                        {
                            Cv2.CvtColor(frame, gray, ColorConversionCodes.BGR2GRAY);
                            Cv2.Resize(gray, small, new OpenCvSharp.Size(sampleW, sampleH));
                            byte[] current = new byte[sampleW * sampleH];
                            Marshal.Copy(small.Data, current, 0, current.Length);

                            if (prevGray is not null)
                            {
                                double score = MotionAnalyzer.ComputeMotionScore(prevGray, current, sampleW, sampleH, region);
                                if (MotionAnalyzer.IsMotionTriggered(score, settings.MotionSensitivity))
                                {
                                    prevGray = current;
                                    motionTriggered = true;
                                    break;
                                }
                            }
                            prevGray = current;
                        }
                        await Task.Delay(150, ct);
                    }
                }
                finally
                {
                    _captureLock.Release();
                }

                if (motionTriggered && !ct.IsCancellationRequested && !_isRecording && !_captureRequested)
                {
                    onMotionDetected(1.0);
                    await Task.Delay(2500, ct);
                }
                else if (_captureRequested)
                {
                    await Task.Delay(300, ct);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.Warn("MotionWatch", $"Motion monitor degraded: {ex.Message}");
                await Task.Delay(4000, ct);
            }
        }
    }

    private void TryStartAudioCapture(
        string datedDir,
        string fileName,
        out WaveInEvent? waveIn,
        out WaveFileWriter? writer,
        out string? wavPath)
    {
        waveIn = null;
        writer = null;
        wavPath = null;
        try
        {
            if (WaveInEvent.DeviceCount <= 0) return;
            wavPath = Path.Combine(datedDir, fileName);
            var wIn = new WaveInEvent { WaveFormat = new WaveFormat(16000, 1) };
            var wWriter = new WaveFileWriter(wavPath, wIn.WaveFormat);
            wIn.DataAvailable += (_, e) => wWriter.Write(e.Buffer, 0, e.BytesRecorded);
            wIn.StartRecording();
            waveIn = wIn;
            writer = wWriter;
        }
        catch (Exception ex)
        {
            _logger.Warn("CameraCapture", $"Microphone capture unavailable: {ex.Message}");
            wavPath = null;
        }
    }

    private static void TryStopAudioCapture(WaveInEvent? waveIn, WaveFileWriter? writer)
    {
        try { waveIn?.StopRecording(); } catch { }
        try { waveIn?.Dispose(); } catch { }
        try { writer?.Dispose(); } catch { }
    }

    public void Dispose()
    {
        _captureLock.Dispose();
    }
}
