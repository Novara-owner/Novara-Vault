using System.Diagnostics;
using System.Text.Json;
using Novara.Models;

namespace Novara.Services;







public static class StickySync
{
    public static string JsonPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        App.DataDirName, "stickies.json");

    public static string? HostExePath { get; } = FindHostExe();



    private static void Save(StickyData data)
    {
        var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });



        var tmp = JsonPath + "." + Environment.ProcessId + ".tmp";
        try
        {
            File.WriteAllText(tmp, json);
            File.Move(tmp, JsonPath, true);
        }
        catch
        {
            try { File.Delete(tmp); } catch { }
            throw;
        }
    }


    private static string? FindHostExe()
    {




        var subFolder = Path.Combine(AppContext.BaseDirectory, "Host", "StickNoteHost.exe");
        if (File.Exists(subFolder)) return subFolder;


        var sideBySide = Path.Combine(AppContext.BaseDirectory, "StickNoteHost.exe");
        if (File.Exists(sideBySide)) return sideBySide;







        for (var dir = Path.GetFullPath(AppContext.BaseDirectory); ; )
        {
            if (Directory.Exists(Path.Combine(dir, "StickNoteHost")))
            {
                var hostRoot = Path.Combine(dir, "StickNoteHost");
#if DEBUG
                foreach (var cfg in new[] { "Debug", "Release" })
#else
                foreach (var cfg in new[] { "Release", "Debug" })
#endif
                {
                    foreach (var platform in new[] { Path.Combine("bin", "x64"), Path.Combine("bin") })
                    {
                        var cfgDir = Path.Combine(hostRoot, platform, cfg);
                        if (!Directory.Exists(cfgDir)) continue;




                        if (FindNewestTfmHostExe(cfgDir) is { } dev) return dev;
                    }
                }
            }
            var parent = Directory.GetParent(dir)?.FullName;
            if (string.IsNullOrEmpty(parent) || parent == dir) break;
            dir = parent;
        }
        return null;
    }




    private static string? FindNewestTfmHostExe(string cfgDir)
    {
        if (!Directory.Exists(cfgDir)) return null;
        string? best = null;
        Version? bestVer = null;
        try
        {
            foreach (var tfmDir in Directory.EnumerateDirectories(cfgDir, "net*-windows*"))
            {
                var head = Path.GetFileName(tfmDir).Substring("net".Length);
                var dash = head.IndexOf('-');
                if (dash >= 0) head = head[..dash];
                if (!Version.TryParse(head, out var ver)) continue;

                var exe = Path.Combine(tfmDir, "win-x64", "StickNoteHost.exe");
                if (!File.Exists(exe)) continue;
                if (bestVer == null || ver > bestVer) { best = exe; bestVer = ver; }
            }
        }
        catch { return best; }
        return best;
    }

    public static string ResolveTheme() =>
        App.MainWindow is Microsoft.UI.Xaml.Window w
            && w.Content is Microsoft.UI.Xaml.FrameworkElement fe
            && fe.ActualTheme == Microsoft.UI.Xaml.ElementTheme.Light
            ? "light" : "dark";





    private static void ApplyThemeAndLanguage(StickyData data, string? theme = null, string? language = null)
    {
        if (App.MainWindow is null) return;


        data.Theme = theme ?? ResolveTheme();
        data.Language = language ?? App.CurrentLanguage;
    }



    public static bool SendToDesktop(string id, string kind, string title, string content, List<StickyTodoItem>? items = null)
    {
        try
        {
            var dir = Path.GetDirectoryName(JsonPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            using (StickiesLock.EnterForWrite())
            {
                var data = Load();
                if (data == null) return false;
                var notes = data.Notes ?? new List<StickyNote>();
                var existing = notes.FirstOrDefault(n => n.Id == id);
                if (existing != null)
                {
                    existing.Kind = kind; existing.Title = title; existing.Content = content; existing.Items = items;
                }
                else
                {

                    notes.Add(new StickyNote { Id = id, Kind = kind, Title = title, Content = content, Items = items, Color = PaperTheme.CurrentStickyColorKey });
                }
                ApplyThemeAndLanguage(data);
                data.Notes = notes;
                RecordOwnWrite(id, items);
                Save(data);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"StickySync.SendToDesktop 失败: {ex}");
            if (Guid.TryParse(id, out var cg)) ClearOwnWrite(cg);
            return false;
        }



        if (HostRunning) return true;
        try
        {
            if (!string.IsNullOrEmpty(HostExePath) && File.Exists(HostExePath))
            {
                Process.Start(new ProcessStartInfo { FileName = HostExePath, UseShellExecute = true });
                return true;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"唤起 StickNoteHost 失败: {ex}");
        }
        return false;
    }




    public static (bool Written, bool HostReady) AddReminder(string content, DateTimeOffset dueTime)
    {
        try
        {
            var dir = Path.GetDirectoryName(JsonPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            using (StickiesLock.EnterForWrite())
            {
                var data = Load();
                if (data == null) return (false, false);
                var notes = data.Notes ?? new List<StickyNote>();
                notes.Add(new StickyNote { Id = Guid.NewGuid().ToString(), Kind = "reminder", Title = "", Content = content, DueTime = dueTime });
                ApplyThemeAndLanguage(data);
                data.Notes = notes;
                Save(data);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"StickySync.AddReminder 失败: {ex}");
            return (false, false);
        }


        return (true, EnsureHostReady());
    }




    public static (bool Written, bool HostReady) UpdateReminder(string id, string content, DateTimeOffset dueTime)
    {
        try
        {
            using (StickiesLock.EnterForWrite())
            {
                var data = Load();
                if (data == null) return (false, false);
                var notes = data.Notes ?? new List<StickyNote>();
                var existing = notes.FirstOrDefault(n => n.Id == id);
                if (existing == null) return (false, false);
                existing.Content = content;
                existing.DueTime = dueTime;
                ApplyThemeAndLanguage(data);
                data.Notes = notes;
                Save(data);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"StickySync.UpdateReminder 失败: {ex}");
            return (false, false);
        }
        return (true, HostRunning);
    }


    private static bool EnsureHostReady()
    {
        if (HostRunning) return true;
        try
        {
            if (!string.IsNullOrEmpty(HostExePath) && File.Exists(HostExePath))
            {
                Process.Start(new ProcessStartInfo { FileName = HostExePath, UseShellExecute = true });
                return true;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"唤起 StickNoteHost 失败: {ex}");
        }
        return false;
    }


    public static void LaunchHost()
    {
        try
        {
            if (!string.IsNullOrEmpty(HostExePath) && File.Exists(HostExePath))
                Process.Start(new ProcessStartInfo { FileName = HostExePath, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"唤起 StickNoteHost 失败: {ex}");
        }
    }


    public static bool HasDesktopCards()
    {
        try { return Load()?.Notes?.Count > 0; } catch { return false; }
    }





    public static bool HostRunning
    {
        get
        {
            try
            {
                using var _ = System.Threading.Mutex.OpenExisting(HostMutexName);


                try
                {
                    using var exiting = System.Threading.EventWaitHandle.OpenExisting(HostExitingEventName);
                    if (exiting.WaitOne(0)) return false;
                }
                catch { }
                return true;
            }
            catch { return false; }
        }
    }

    private static string HostMutexName =>
#if DEBUG
        @"Local\StickNoteHost.Dev";
#else
        @"Local\StickNoteHost";
#endif

    private static string HostExitingEventName =>
#if DEBUG
        @"Local\StickNoteHost.Exiting.Dev";
#else
        @"Local\StickNoteHost.Exiting";
#endif


    public static bool Contains(string id)
    {
        try { return Load()?.Notes?.Any(n => n.Id == id) == true; } catch { return false; }
    }



    public static bool IsOnDesktop(string id) => Contains(id);



    public static bool UpdateNote(string id, string kind, string title, string content, List<StickyTodoItem>? items = null)
    {
        try
        {
            using (StickiesLock.EnterForWrite())
            {
                var data = Load();
                if (data == null) return false;
                var notes = data.Notes ?? new List<StickyNote>();
                var existing = notes.FirstOrDefault(n => n.Id == id);
                if (existing == null) return true;
                existing.Kind = kind; existing.Title = title; existing.Content = content; existing.Items = items;
                ApplyThemeAndLanguage(data);
                RecordOwnWrite(id, items);
                Save(data);
            }
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"StickySync.UpdateNote 失败: {ex}");
            CrashLogger.LogNote("StickySync.UpdateNote", ex.Message);
            if (Guid.TryParse(id, out var cg)) ClearOwnWrite(cg);
            return false;
        }
    }


    public static bool RemoveNote(string id)
    {
        try
        {
            using (StickiesLock.EnterForWrite())
            {
                var data = Load();
                if (data == null) return false;
                var notes = data.Notes ?? new List<StickyNote>();
                if (notes.RemoveAll(n => n.Id == id) == 0) return true;
                data.Notes = notes;
                Save(data);
                if (Guid.TryParse(id, out var rg)) ClearOwnWrite(rg);
            }
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"StickySync.RemoveNote 失败: {ex}");
            CrashLogger.LogNote("StickySync.RemoveNote", ex.Message);
            return false;
        }
    }


    public static bool UpdateTheme(string theme)
    {
        try
        {
            using (StickiesLock.EnterForWrite())
            {
                var data = Load();
                if (data == null) return false;
                if ((data.Notes?.Count ?? 0) == 0) return true;
                data.Theme = theme;
                Save(data);
            }
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"StickySync.UpdateTheme 失败: {ex}");
            CrashLogger.LogNote("StickySync.UpdateTheme", ex.Message);
            return false;
        }
    }


    public static bool UpdateLanguage(string lang)
    {
        try
        {
            using (StickiesLock.EnterForWrite())
            {
                var data = Load();
                if (data == null) return false;
                if ((data.Notes?.Count ?? 0) == 0) return true;
                data.Language = lang;
                Save(data);
            }
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"StickySync.UpdateLanguage failed: {ex}");
            CrashLogger.LogNote("StickySync.UpdateLanguage", ex.Message);
            return false;
        }
    }

    public static StickyData? Load()
    {
        try
        {
            if (!File.Exists(JsonPath)) return new StickyData();
            return JsonSerializer.Deserialize<StickyData>(File.ReadAllText(JsonPath));
        }
        catch { }
        return null;
    }




    public static bool ClearAllNotes()
    {
        try
        {
            using (StickiesLock.EnterForWrite())
            {
                var data = Load();
                if (data == null || data.Notes is not { Count: > 0 }) return true;
                data.Notes = new List<StickyNote>();
                ClearAllOwnWrites();
                Save(data);
            }
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"StickySync.ClearAllNotes failed: {ex}");
            CrashLogger.LogNote("StickySync.ClearAllNotes", ex.Message);
            return false;
        }
    }






    public static bool ReconcileDesktopCards(string? theme = null, string? language = null)
    {
        try
        {


            var store = App.Store;
            if (store is null || !store.IsLoaded) return false;
            var db = store.Database;
            if (db == null) return false;
            using (StickiesLock.EnterForWrite())
            {
                var data = Load();
                if (data == null) return false;
                if (data.Notes is not { Count: > 0 }) return true;
                var todos = db.TodoCards.Where(x => !x.IsDeleted).ToDictionary(x => x.Id.ToString(), StringComparer.Ordinal);
                var notes = db.NoteCards.Where(x => !x.IsDeleted).ToDictionary(x => x.Id.ToString(), StringComparer.Ordinal);
                var kept = new List<StickyNote>(data.Notes.Count);
                var dropped = false;
                foreach (var card in data.Notes)
                {
                    if (card.Kind == "todo" && todos.TryGetValue(card.Id, out var t))
                    {
                        card.Title = t.Title ?? "";
                        card.Content = "";
                        var items = new List<StickyTodoItem>
                        {
                            new() { Label = t.MainText ?? "", Checked = t.CheckedStates.Count > 0 && t.CheckedStates[0] },
                        };
                        for (int i = 0; i < t.SubTexts.Count; i++)
                            items.Add(new StickyTodoItem
                            {
                                Label = t.SubTexts[i] ?? "",
                                Checked = i + 1 < t.CheckedStates.Count && t.CheckedStates[i + 1],
                            });
                        card.Items = items;
                        kept.Add(card);
                    }
                    else if (card.Kind == "note" && notes.TryGetValue(card.Id, out var n))
                    {
                        card.Title = n.Title ?? "";
                        card.Content = n.Content ?? "";
                        kept.Add(card);
                    }
                    else if (card.Kind is not ("todo" or "note"))
                    {
                        kept.Add(card);
                    }
                    else dropped = true;
                }
                if (dropped) data.Notes = kept;
                ApplyThemeAndLanguage(data, theme, language);
                Save(data);
                return true;
            }
        }
        catch (Exception ex)
        {
            CrashLogger.LogNote("StickySync.ReconcileDesktopCards", ex.Message);
            return false;
        }
    }







    private static FileSystemWatcher? _watcher;
    private static Action<Guid, List<bool>>? _onTodoChanged;
    private static bool _applying;





    private static readonly Dictionary<Guid, List<bool>> _ownWrites = new();
    private static readonly object _ownWritesGate = new();


    private static void RecordOwnWrite(string id, List<StickyTodoItem>? items)
    {
        if (items == null || !Guid.TryParse(id, out var g)) return;
        var states = items.Select(x => x.Checked).ToList();
        lock (_ownWritesGate) { _ownWrites[g] = states; }
    }


    private static bool TryGetOwnWrite(Guid id, out List<bool> states)
    {
        lock (_ownWritesGate)
        {
            if (_ownWrites.TryGetValue(id, out var s)) { states = new List<bool>(s); return true; }
        }
        states = null!;
        return false;
    }


    private static void ClearOwnWrite(Guid id)
    {
        lock (_ownWritesGate) { _ownWrites.Remove(id); }
    }

    private static void ClearAllOwnWrites()
    {
        lock (_ownWritesGate) { _ownWrites.Clear(); }
    }


    public static void StartWatching(Action<Guid, List<bool>> onTodoChanged)
    {
        _onTodoChanged = onTodoChanged;
        try
        {
            var dir = Path.GetDirectoryName(JsonPath);
            if (string.IsNullOrEmpty(dir)) return;



            Directory.CreateDirectory(dir);
            if (_watcher != null) return;
            _watcher = new FileSystemWatcher(dir, "stickies.json")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                EnableRaisingEvents = true,
            };
            _watcher.Changed += OnFileChanged;
            _watcher.Created += OnFileChanged;
            _watcher.Deleted += OnFileChanged;
            _watcher.Renamed += OnFileChanged;


            ApplyTodoChanges();

            _watcher.Error += (_, _) => App.UiQueue?.TryEnqueue(() =>
            {
                try { _watcher?.Dispose(); } catch { }
                _watcher = null;
                StartWatching(_onTodoChanged!);
                ApplyTodoChanges();
            });
        }
        catch { }
    }

    private static void OnFileChanged(object sender, FileSystemEventArgs e) =>
        App.UiQueue?.TryEnqueue(ApplyTodoChanges);




    private static void ApplyTodoChanges()
    {
        if (_applying) return;


        if (App.Store?.IsSaveSuppressed == true) return;
        _applying = true;
        try
        {
            var db = App.Store?.Database;
            if (db == null) return;
            var data = Load();
            if (data?.Notes is not { Count: > 0 }) return;
            bool changed = false;
            foreach (var n in data.Notes)
            {
                if (n.Kind != "todo" || n.Items == null) continue;
                if (!Guid.TryParse(n.Id, out var id)) continue;
                var todo = db.TodoCards.FirstOrDefault(x => x.Id == id);





                if (todo == null || todo.IsDeleted) continue;




                var fileStates = n.Items.Select(x => x.Checked).ToList();
                if (TryGetOwnWrite(id, out var own) && StatesEqual(own, fileStates))
                    continue;


                ClearOwnWrite(id);

                var states = BuildStatesFromItems(todo, n.Items);
                if (StatesEqual(todo.CheckedStates, states)) continue;
                todo.CheckedStates = states;
                changed = true;
                _onTodoChanged?.Invoke(id, states);
            }


            if (changed)
            {
                App.Store?.SaveAsync();


                App.MainWindow?.NotifyExternalDbMutation();
            }
        }
        catch (Exception ex) { CrashLogger.LogNote("StickySync.ApplyTodoChanges", ex.Message); }
        finally { _applying = false; }
    }



    private static List<bool> BuildStatesFromItems(TodoCard todo, List<StickyTodoItem> items)
    {
        int total = 1 + (todo.SubTexts?.Count ?? 0);
        var states = new List<bool>(total);
        for (int i = 0; i < total; i++) states.Add(i < items.Count && items[i].Checked);
        return states;
    }

    private static bool StatesEqual(List<bool> a, List<bool> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
        return true;
    }
}

public class StickyData
{
    public string Theme { get; set; } = "light";
    public string Language { get; set; } = "zh-CN";
    public List<StickyNote>? Notes { get; set; } = new();
}

public class StickyNote
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "todo";
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";

    public DateTimeOffset? DueTime { get; set; }


    public List<StickyTodoItem>? Items { get; set; }


    public string? Color { get; set; }

    public int? W { get; set; }
    public int? H { get; set; }
}


public class StickyTodoItem
{
    public string Label { get; set; } = "";
    public bool Checked { get; set; }
}






internal static class StickiesLock
{
    private static readonly Mutex Mutex = new(false, MutexName);

    private static string MutexName =>
#if DEBUG
        @"Local\Novara.Stickies.Dev";
#else
        @"Local\Novara.Stickies";
#endif

    public static IDisposable Enter()
    {




        return EnterCore(out _);
    }




    public static IDisposable EnterForWrite()
    {
        var gate = EnterCore(out var acquired);
        if (!acquired) throw new TimeoutException("stickies.json write lock was not acquired");
        return gate;
    }

    private static IDisposable EnterCore(out bool acquired)
    {
        acquired = false;
        try { acquired = Mutex.WaitOne(TimeSpan.FromSeconds(3)); }
        catch (AbandonedMutexException) { acquired = true; }
        return new Releaser(acquired ? Mutex : null);
    }

    private sealed class Releaser : IDisposable
    {
        private Mutex? _m;
        public Releaser(Mutex? m) => _m = m;
        public void Dispose()
        {
            try { _m?.ReleaseMutex(); } catch { }
            _m = null;
        }
    }
}
