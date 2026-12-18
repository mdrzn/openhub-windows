namespace OpenHub.Core.Input;

public sealed record Binding(string Trigger, string Mode, string Sequence)
{
    public static readonly string[] Triggers = [..Enumerable.Range(1,11).Select(i=>$"F{i}"),
        ..Enumerable.Range(3,8).Select(i=>$"G502 bit {i}")];
    public static readonly string[] Modes = ["Once", "Hold", "Repeat", "Toggle"];

    public int[]? DpiLevels()
    {
        if (Sequence?.StartsWith("CycleDpi ", StringComparison.OrdinalIgnoreCase) != true) return null;
        var parts = Sequence.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToArray();
        if (Trigger != "G502 bit 8" || Mode != "Once" || parts.Length is < 2 or > 5 ||
            parts.Any(s => !int.TryParse(s, out int n) || n is < 100 or > 25600 || n % 50 != 0))
            throw new InvalidDataException("Use G9, Once and CycleDpi with 2–5 DPI levels.");
        var levels = parts.Select(int.Parse).ToArray();
        if (levels.Distinct().Count() != levels.Length) throw new InvalidDataException("Duplicate DPI level.");
        return levels;
    }

    public MacroStep[] Compile()
    {
        if (!Triggers.Contains(Trigger) || !Modes.Contains(Mode)) throw new InvalidDataException("Unknown button or playback mode.");
        if (string.IsNullOrWhiteSpace(Sequence) || Sequence.Length > 1000) throw new InvalidDataException("Enter a shortcut or a sequence.");
        if (DpiLevels() != null) return [];
        var steps = Sequence.Split(';', StringSplitOptions.TrimEntries).Select(MacroStep.Parse).ToArray();
        if (steps.Length > 40 || steps.All(s => s.Keys.Length == 0)) throw new InvalidDataException("Use 1–40 steps and at least one shortcut.");
        if (Mode == "Hold" && steps.Length != 1) throw new InvalidDataException("Hold supports one chord.");
        return steps;
    }

    public static void Validate(Binding[] bindings)
    {
        if (bindings == null || bindings.Any(b => b == null) || bindings.DistinctBy(b => b.Trigger).Count() != bindings.Length)
            throw new InvalidDataException("Each button can be assigned only once.");
        var triggers = bindings.Where(b => b.Trigger.StartsWith('F')).Select(b => MacroStep.Code(b.Trigger)).ToHashSet();
        foreach (var b in bindings)
            if (b.Compile().SelectMany(s => s.Keys).Any(triggers.Contains))
                throw new InvalidDataException("A macro cannot emit a bound function key.");
    }
}

public record MacroStep(byte[] Keys, int Delay, int PressMs = 22, int GapMs = 18)
{
    static readonly Dictionary<string, byte> Codes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ctrl"] = 17,
        ["Alt"] = 18,
        ["Shift"] = 16,
        ["Win"] = 91,
        ["Enter"] = 13,
        ["Space"] = 32,
        ["Tab"] = 9,
        ["Esc"] = 27,
        ["Backspace"] = 8,
        ["Delete"] = 46,
        ["Home"] = 36,
        ["End"] = 35,
        ["PageUp"] = 33,
        ["PageDown"] = 34,
        ["Left"] = 37,
        ["Up"] = 38,
        ["Right"] = 39,
        ["Down"] = 40,
        ["Insert"] = 45,
        ["PrintScreen"] = 44,
        ["PlayPause"] = 179,
        ["NextTrack"] = 176,
        ["PrevTrack"] = 177,
        ["Stop"] = 178,
        ["Mute"] = 173,
        ["VolumeUp"] = 175,
        ["VolumeDown"] = 174
    };
    public static byte Code(string key)
    {
        if (Codes.TryGetValue(key, out var code)) return code;
        if (key.Length == 1 && char.IsAsciiLetterOrDigit(key[0])) return (byte)char.ToUpperInvariant(key[0]);
        if (key.StartsWith("F", StringComparison.OrdinalIgnoreCase) && int.TryParse(key[1..], out int fn) && fn is >= 1 and <= 24) return (byte)(111 + fn);
        throw new InvalidDataException($"Unknown key: {key}");
    }

    public static MacroStep Parse(string text)
    {
        if (text.StartsWith("click ", StringComparison.OrdinalIgnoreCase))
        {
            var fields = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            byte button = fields.Length >= 2 ? fields[1].ToLowerInvariant() switch
            {
                "left" => (byte)1,
                "right" => (byte)2,
                "middle" => (byte)4,
                _ => throw new InvalidDataException("Use click left, right or middle.")
            } : throw new InvalidDataException("Missing mouse button.");
            int hold = 50;
            if (fields.Length > 3 || (fields.Length == 3 && (!int.TryParse(fields[2], out hold) || hold is < 10 or > 2000)))
                throw new InvalidDataException("Use click left 50 with a duration of 10–2000 ms.");
            return new([button], 0, hold, 0);
        }
        if (text.StartsWith("wait ", StringComparison.OrdinalIgnoreCase))
        {
            if (!int.TryParse(text[5..], out int delay) || delay is < 10 or > 10000) throw new InvalidDataException("Wait must be 10–10000 ms.");
            return new([], delay);
        }
        byte[] keys = text.Split('+', StringSplitOptions.TrimEntries).Select(Code).ToArray();
        if (keys.Length > 5 || keys.Distinct().Count() != keys.Length || keys.SkipLast(1).Any(k => k is not (16 or 17 or 18 or 91)))
            throw new InvalidDataException("Use modifiers followed by one key, e.g. Ctrl+Shift+S.");
        return new(keys, 0);
    }
}

public interface IKeyOutput
{
    void Send(byte key, bool down);
}

/// <summary>One exclusive playback stream. Always release in reverse order, even after focus loss.</summary>
public sealed class MacroPlayer(IKeyOutput output)
{
    readonly SemaphoreSlim gate = new(1, 1);
    public async Task Run(Binding binding, Func<bool> valid, CancellationToken cancel)
    {
        var steps = binding.Compile();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        var token = limit.Token;
        await gate.WaitAsync(token);
        try
        {
            do
            {
                foreach (var step in steps)
                {
                    if (!valid()) return;
                    token.ThrowIfCancellationRequested();
                    if (step.Delay > 0) { await Task.Delay(step.Delay, token); continue; }
                    var held = new Stack<byte>();
                    try
                    {
                        foreach (var key in step.Keys)
                        {
                            token.ThrowIfCancellationRequested();
                            if (!valid()) return;
                            output.Send(key, true);
                            held.Push(key);
                        }
                        if (binding.Mode == "Hold") { while (valid()) await Task.Delay(20, token); }
                        else await Task.Delay(step.PressMs, token);
                    }
                    finally
                    {
                        Exception? failure = null;
                        while (held.TryPop(out byte key))
                            try { output.Send(key, false); } catch (Exception ex) { failure = ex; }
                        if (failure != null) throw failure;
                    }
                    if (step.GapMs != 0) await Task.Delay(step.GapMs, token);
                }
                if (binding.Mode is not ("Repeat" or "Toggle")) return;
                await Task.Delay(90, token);
            } while (valid());
        }
        finally { gate.Release(); }
    }
}
