namespace OpenHub.Core.Features;

public enum SceneMode { Wave, Pulse, Screen, Playback }

public sealed record Scene(SceneMode Mode, Rgb Color, int Period, int Brightness)
{
    public void Validate()
    {
        if (!Enum.IsDefined(Mode) || Period is < 1000 or > 60000 || Brightness is < 1 or > 100)
            throw new InvalidDataException("Choose 1000–60000 ms and 1–100% brightness.");
    }

    public Rgb At(long time, int index, int count, double peak, Rgb screen)
    {
        double phase = time / (double)Period;
        if (Mode == SceneMode.Wave) return KeyPaint.Spectrum(phase - index / (double)count, Brightness);
        var baseColor = Mode == SceneMode.Screen ? screen : Color;
        double scale = Brightness / 100.0 * (Mode switch
        {
            SceneMode.Pulse => 0.12 + 0.88 * (0.5 + 0.5 * Math.Sin(phase * Math.Tau)),
            SceneMode.Playback => Math.Sqrt(Math.Clamp(peak, 0, 1)),
            _ => 1
        });
        byte Channel(byte n) => (byte)Math.Round(n * scale);
        return new(Channel(baseColor.R), Channel(baseColor.G), Channel(baseColor.B));
    }
}

public interface ISceneSample : IDisposable
{
    (double Peak, Rgb Screen) Read();
}
