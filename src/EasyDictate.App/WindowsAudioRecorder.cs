using NAudio.Wave;
using System.IO;

namespace EasyDictate.App;

public sealed class WindowsAudioRecorder : IDisposable
{
    private WaveInEvent? input;
    private WaveFileWriter? writer;
    private TaskCompletionSource<string>? stopped;
    private string? audioPath;

    public string? CurrentAudioPath => audioPath;

    public void Start(string path)
    {
        if (input is not null)
        {
            throw new InvalidOperationException("Recording is already in progress.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        audioPath = path;
        stopped = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        input = new WaveInEvent
        {
            DeviceNumber = 0,
            WaveFormat = new WaveFormat(16000, 16, 1),
            BufferMilliseconds = 100,
        };
        writer = new WaveFileWriter(path, input.WaveFormat);
        input.DataAvailable += OnDataAvailable;
        input.RecordingStopped += OnRecordingStopped;
        input.StartRecording();
    }

    public Task<string> StopAsync()
    {
        if (input is null || stopped is null)
        {
            throw new InvalidOperationException("No recording is in progress.");
        }
        input.StopRecording();
        return stopped.Task;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        writer?.Write(e.Buffer, 0, e.BytesRecorded);
        writer?.Flush();
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        var completion = stopped;
        var completedPath = audioPath;
        writer?.Dispose();
        writer = null;
        if (input is not null)
        {
            input.DataAvailable -= OnDataAvailable;
            input.RecordingStopped -= OnRecordingStopped;
            input.Dispose();
            input = null;
        }
        audioPath = null;
        stopped = null;

        if (e.Exception is not null)
        {
            completion?.TrySetException(e.Exception);
        }
        else if (completedPath is null || !File.Exists(completedPath) || new FileInfo(completedPath).Length <= 44)
        {
            completion?.TrySetException(new InvalidOperationException("No microphone sound was recorded."));
        }
        else
        {
            completion?.TrySetResult(completedPath!);
        }
    }

    public void Dispose()
    {
        input?.StopRecording();
        input?.Dispose();
        writer?.Dispose();
    }
}
