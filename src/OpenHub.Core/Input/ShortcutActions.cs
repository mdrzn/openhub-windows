namespace OpenHub.Core.Input;

public sealed record ShortcutAction(string Group,string Label,string Command)
{
    public static readonly IReadOnlyList<ShortcutAction> All = Build();

    static List<ShortcutAction> Build()
    {
        List<ShortcutAction> items=[];
        void Add(string group, params (string Name,string Code)[] actions) =>
            items.AddRange(actions.Select(a=>new ShortcutAction(group,a.Name,a.Code)));
        Add("Navigation",("←  Left arrow","Left"),("→  Right arrow","Right"),("↑  Up arrow","Up"),("↓  Down arrow","Down"),
            ("Page up","PageUp"),("Page down","PageDown"),("Home","Home"),("End","End"));
        Add("Media",("Play / pause","PlayPause"),("Previous track","PrevTrack"),("Next track","NextTrack"),("Stop","Stop"),
            ("Volume up","VolumeUp"),("Volume down","VolumeDown"),("Mute audio","Mute"));
        Add("Windows",("Start menu","Win"),("Show desktop","Win+D"),("File Explorer","Win+E"),("Switch apps","Alt+Tab"),
            ("Task view","Win+Tab"),("Settings","Win+I"),("Screenshot area","Win+Shift+S"),("Clipboard history","Win+V"),
            ("Search","Win+S"),("Task Manager","Ctrl+Shift+Esc"),("Snap left","Win+Left"),("Snap right","Win+Right"));
        Add("Editing",("Copy","Ctrl+C"),("Paste","Ctrl+V"),("Cut","Ctrl+X"),("Select all","Ctrl+A"),("Undo","Ctrl+Z"),
            ("Redo","Ctrl+Y"),("Save","Ctrl+S"),("Find","Ctrl+F"));
        Add("Browser",("Back","Alt+Left"),("Forward","Alt+Right"),("New tab","Ctrl+T"),("Close tab","Ctrl+W"),
            ("Reopen tab","Ctrl+Shift+T"),("Next tab","Ctrl+Tab"),("Previous tab","Ctrl+Shift+Tab"),("Refresh","Ctrl+R"));
        Add("Mouse",("Left click","click left"),("Right click","click right"),("Middle click","click middle"),
            ("Cycle DPI","CycleDpi 1400 2400 3200 6400"));
        foreach(var key in "Enter Space Tab Esc Backspace Delete Insert PrintScreen Ctrl Alt Shift".Split(' ')
            .Concat("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".Select(c=>c.ToString())).Concat(Enumerable.Range(1,24).Select(n=>$"F{n}")))
            items.Add(new("Keyboard",key,key));
        return items;
    }

    public static string Describe(string sequence)
    {
        if(string.IsNullOrWhiteSpace(sequence)) return "Choose action…";
        if(sequence.StartsWith("CycleDpi ",StringComparison.OrdinalIgnoreCase))
            return "Cycle DPI   ·   "+sequence[9..].Replace(" "," → ");
        return string.Join("  ›  ",sequence.Split(';',StringSplitOptions.TrimEntries).Select(step=>
            All.FirstOrDefault(x=>x.Command.Equals(step,StringComparison.OrdinalIgnoreCase))?.Label ?? step));
    }
}
