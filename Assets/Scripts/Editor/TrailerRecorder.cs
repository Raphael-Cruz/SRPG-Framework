using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

/// <summary>
/// Trailer tool: records the Game view to an MP4 (1920x1080, constant 30 fps - the game runs frame by frame at that
/// rate while recording, so heavy scenes still come out smooth). Start(name) ... Stop(), in Play mode.
/// The clips go to Recordings/Trailer (outside Assets, not imported).
/// </summary>
public static class TrailerRecorder
{
    public const string Folder = "Recordings/Trailer/";
    static RecorderController _ctrl;

    public static bool IsRecording => _ctrl != null && _ctrl.IsRecording();

    public static void Start(string clipName, int width = 1920, int height = 1080, float fps = 30f)
    {
        Stop();
        System.IO.Directory.CreateDirectory(Folder);
        var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = clipName;
        movie.Enabled = true;
        movie.EncoderSettings = new CoreEncoderSettings
        {
            Codec = CoreEncoderSettings.OutputCodec.MP4,
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
        };
        movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = width, OutputHeight = height };
        movie.AudioInputSettings.PreserveAudio = false;
        movie.OutputFile = Folder + clipName;
        settings.AddRecorderSettings(movie);
        settings.SetRecordModeToManual();
        settings.FrameRatePlayback = FrameRatePlayback.Constant;
        settings.FrameRate = fps;
        settings.CapFrameRate = true;
        _ctrl = new RecorderController(settings);
        _ctrl.PrepareRecording();
        _ctrl.StartRecording();
    }

    public static void Stop()
    {
        if (_ctrl == null) return;
        if (_ctrl.IsRecording()) _ctrl.StopRecording();
        _ctrl = null;
    }
}
