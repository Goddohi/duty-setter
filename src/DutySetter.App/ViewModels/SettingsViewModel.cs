using System.ComponentModel;
using DutySetter.Domain.Defaults;
using DutySetter.Domain.Holidays;
using DutySetter.Domain.Model;
using DutySetter.Domain.Validation;
using DutySetter.Storage;

namespace DutySetter.App.ViewModels;

public sealed class SettingsViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Changed;
    private readonly JsonStore store;
    // Keep the persisted value before holiday merging and any editor transformations.
    internal RosterSnapshot? StoredSnapshot { get; private set; }
    private const string UiPreferencesFile = "ui-preferences.json";
    public bool HideRetiredWorkers { get; private set; }
    public Settings Current { get; private set; } = DefaultSettings.Create();
    private IReadOnlyList<PatternTrack> savedTracks=[];
    public StartPositions Positions { get; private set; } = new(new Dictionary<string, IReadOnlyDictionary<string, TrackPosition>>(), new Dictionary<string, string>(), new Dictionary<string, IReadOnlyList<DeferredTurn>>());
    public bool IsFirstRun { get; private set; } = true;
    public bool ReadOnly { get; private set; }
    public bool CanRetryLoad { get; private set; }
    public bool Busy { get; private set; }
    private bool changed;
    private ISettingsEditor? editor;
    private bool patternDefaultsPrepared;
    public Func<string,bool> ConfirmInputDiscard { get; set; } = _ => false;
    public Func<Settings,Settings> SaveTransform {get;set;}=static s=>s;
    public bool HasPendingInputs => editor?.HasPendingInputs == true;
    public bool Dirty => changed || HasPendingInputs;
    public void AttachEditor(ISettingsEditor value) => editor = value;
    public void DetachEditor() => editor = null;
    public void InputChanged()
    {
        if(HasPendingInputs&&Message.StartsWith("저장했습니다",StringComparison.Ordinal))Message="변경 내용을 저장해 주세요.";
        Notify();
    }
    public void DiscardInputs() { editor?.DiscardInputs(); Notify(); }
    public bool ApplyInputs() => editor?.TryApplyInputs() ?? true;
    public bool ConfirmDiscardPendingInputs(string message)
    {
        if (!HasPendingInputs) return true;
        if (!ConfirmInputDiscard(message)) return false;
        DiscardInputs(); return true;
    }
    public string Message { get; private set; } = "근무자부터 차근차근 등록하세요.";
    public string Root => store.Root;
    public SettingsViewModel(string root) => store = new(root);
    private void Notify() { PropertyChanged?.Invoke(this, new(null)); Changed?.Invoke(); }
    public void Inform(string message) { Message = message; Notify(); }
    public async Task LoadAsync()
    {
        if (Busy) return;
        Busy = true;
        Notify();
        try
        {
            await LoadSettingsAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException or ArgumentException)
        {
            ReadOnly = true;
            CanRetryLoad = true;
            Message = "저장 복구에 실패해 원본과 복구 기록을 보존하고 읽기 전용으로 열었습니다. 파일을 확인한 뒤 ‘설정 다시 불러오기’를 눌러 주세요. " + ex.Message;
        }
        finally { Busy = false; Notify(); }
    }

    // Saving and reopening must agree on built-in dates, suppressed dates and aliases.
    private static Settings WithBuiltInHolidays(Settings settings)
    {
        var defaults = HolidayCatalog.BuiltIn().Where(h => settings.RemovedHolidayDates?.Contains(h.Date) != true).ToArray();
        return settings with { Holidays = HolidayCatalog.Merge(defaults, settings.Holidays) };
    }

    private async Task LoadSettingsAsync()
    {
        var read = await store.LoadAfterRecoveryAsync<RosterSnapshot>("configuration.json");
        var preferences = await store.LoadAsync<UiPreferences>(UiPreferencesFile);
        HideRetiredWorkers = preferences.Value?.HideRetiredWorkers ?? false;
        ReadOnly = read.ReadOnly;
        CanRetryLoad = read.SharingViolation;
        Message = CanRetryLoad ? "설정 파일이 잠겨 있습니다. 잠금이 풀린 뒤 ‘설정 다시 불러오기’를 눌러 주세요." : read.Message;
        StoredSnapshot = read.Value;
        if (read.Value is { } snapshot)
        {
            try
            {
                Current = WithBuiltInHolidays(snapshot.Settings);
                savedTracks=Current.Tracks;
                Positions = snapshot.OpeningPositions; IsFirstRun = false;changed=false;
            }
            catch (Exception ex) when (ex is InvalidDataException or NullReferenceException or ArgumentException)
            { ReadOnly = true; Message = "저장본의 설정이 불완전합니다. 읽기 전용으로 원본을 보존합니다. " + ex.Message; }
        }
    }

    public async Task<bool> SaveHideRetiredWorkersAsync(bool hide)
    {
        if (ReadOnly || Busy) return false;
        try
        {
            await store.SaveAsync(UiPreferencesFile, new UiPreferences(1, hide));
            HideRetiredWorkers = hide;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException)
        {
            Inform("퇴사자 숨기기 설정을 저장하지 못했습니다. 기존 표시 설정을 유지합니다.");
            return false;
        }
    }
    public bool Change(Settings candidate, StartPositions? positions = null) => ApplySettings(candidate, positions, true);

    internal void InitializeDefaults(Settings settings, StartPositions positions)
    {
        if (IsFirstRun && !Dirty) ApplySettings(settings, positions, false);
    }

    private bool ApplySettings(Settings candidate, StartPositions? positions, bool edited)
    {
        if (ReadOnly || Busy) { Inform("읽기 전용 또는 저장 중에는 변경할 수 없습니다."); return false; }
        var normalized = SettingsNormalizer.Normalize(candidate);
        if (normalized.Rules.Where(r => r.Kind == RuleKind.ShiftSpecific).GroupBy(r => System.Text.Json.JsonSerializer.Serialize(r.Params)).Any(g => g.Count() > 1))
        { Inform("같은 유형별 규칙이 이미 있습니다. 기존 항목을 선택해 수정하세요."); return false; }
        var issues = SettingsValidator.ValidateStored(normalized);
        if (issues.Count > 0) { Inform(string.Join("\n", issues.Select(i => i.MessageKo))); return false; }
        Current = normalized; Positions = positions ?? Positions; changed = edited;
        if (edited) Message = "변경 내용을 저장해 주세요.";
        Notify(); return true;
    }
    public async Task<bool> SaveAsync(CancellationToken ct = default)
    {
        if (ReadOnly || Busy) { Inform("읽기 전용 또는 저장 중입니다."); return false; }
        if (editor is { HasPendingInputs: true } && !editor.TryApplyInputs()) return false;
        var saving=SaveTransform(Current);
        var issues = SettingsValidator.ValidateStored(saving).Concat(SettingsValidator.ValidatePositions(saving, Positions)).ToArray();
        if (issues.Length > 0) { Inform(string.Join("\n", issues.Select(i => i.MessageKo))); return false; }
        Busy = true; Notify();
        try
        {
            var snapshot = PrepareSnapshot(saving, Positions);
            await store.SaveReviewedBatchAsync(new Dictionary<string, object?> { ["configuration.json"] = snapshot },
                new Dictionary<string, object?> { ["configuration.json"] = StoredSnapshot }, ct);
            ApplySnapshot(snapshot);
            return true;
        }
        catch (StoreConflictException ex) { Message = ex.Message; return false; }
        catch (OperationCanceledException) { Message = "저장을 취소했습니다. 직전 저장본은 유지됩니다."; return false; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException)
        { Message = $"변경 내용을 저장하지 못했어요. 다른 프로그램에서 파일을 사용 중인지 확인해 주세요. 직전 저장본은 유지됩니다. 다시 저장할 수 있습니다.\n{ex.Message}"; return false; }
        finally { Busy = false; Notify(); }
    }
    internal RosterSnapshot PrepareSnapshot(Settings saving, StartPositions positions)
    {
        var next = WithBuiltInHolidays(saving) with { SchemaVersion = 1, SettingsVersion = Current.SettingsVersion + 1 };
        var changedToLose = next.Tracks.Where(t => t.LeaveTurnPolicy == LeaveTurnPolicy.LoseTurn &&
            savedTracks.Any(old => old.Id == t.Id && old.LeaveTurnPolicy == LeaveTurnPolicy.ReturnFirst)).Select(t => t.Id).ToHashSet();
        var committed = CleanPositions(next.Tracks, positions, previousTracks: Current.Tracks, clearLeaveOnTracks: changedToLose);
        return new RosterSnapshot(next, committed, [], 0, new([], []));
    }

    internal void ApplySnapshot(RosterSnapshot snapshot)
    {
        StoredSnapshot = snapshot;
        Current = snapshot.Settings;
        savedTracks = Current.Tracks;
        Positions = snapshot.OpeningPositions;
        changed = false;
        IsFirstRun = false;
        Message = "저장했습니다. 다시 실행해도 이 설정이 유지됩니다.";
    }

    public bool SetMode(ScheduleMode mode) => Change(DefaultSettings.SelectMode(Current, mode));
    public async Task<bool> RevertAsync()
    {
        if(ReadOnly||Busy)return false;
        var saved=new SettingsViewModel(Root);await saved.LoadAsync();
        if(saved.ReadOnly){Inform(saved.Message);return false;}
        editor?.DiscardInputs();Current=saved.Current;StoredSnapshot=saved.StoredSnapshot;savedTracks=saved.savedTracks;Positions=saved.Positions;IsFirstRun=saved.IsFirstRun;changed=false;Message="저장하지 않은 입력을 버렸습니다.";Notify();return true;
    }
    private static Settings WithPatternDefaults(Settings settings)
    {
        var rule=settings.Rules.FirstOrDefault(r=>r.Kind==RuleKind.MaxConsecutiveWork)
            ?? new RuleConfig("MAX_CONSECUTIVE_WORK",RuleKind.MaxConsecutiveWork,false,Severity.Recommended,new MaxConsecutiveParams(6));
        return settings with { Rules=settings.Rules.Where(r=>r.Kind!=RuleKind.MaxConsecutiveWork)
            .Append(rule with { Enabled=true,Severity=Severity.Recommended,Params=new MaxConsecutiveParams(6) }).ToArray() };
    }
    public bool PreparePatternConfiguration()
    {
        if (patternDefaultsPrepared || Current.Tracks.Any(t=>t.Form==TrackForm.Pattern)) return true;
        if (!Change(WithPatternDefaults(Current))) return false;
        patternDefaultsPrepared=true; return true;
    }
    public bool ArchiveWorker(string id)
    {
        var tracks = Current.Tracks.Select(t => t with { QueueWorkerIds = t.QueueWorkerIds.Where(x => x != id).ToArray(), PatternWorkerIds = t.PatternWorkerIds.Where(x => x != id).ToArray() }).Where(t => t.Form == TrackForm.Queue ? t.QueueWorkerIds.Count > 0 : t.PatternWorkerIds.Count > 0).ToArray();
        var ids = tracks.Select(t => t.Id).ToHashSet();
        var rules = Current.Rules.Where(r => r.Params is not WorkRelationParams p || p.WorkerA != id && p.WorkerB != id)
            .Where(r => r.Params is not FixedWeekdayParams fixedDays || fixedDays.WorkerId != id && ids.Contains(fixedDays.TrackId))
            .Select(r => r.Params is AllowedWorkersParams a ? r with { Params = a with { WorkerIds = a.WorkerIds.Where(x => x != id).ToArray() } } : r)
            .Select(r => r.Params is DailyStaffingParams d ? r with { Params = d with { Demands = d.Demands.Where(x => x.TrackId is null || ids.Contains(x.TrackId)).ToArray() } } : r).ToArray();
        var p = CleanPositions(tracks, Positions, id, Current.Tracks);
        return Change(Current with { Workers = Current.Workers.Select(w => w.Id == id ? w with { Archived = true } : w).ToArray(), Tracks = tracks, Rules = rules,
            DateExceptions = Current.DateExceptions.Select(e => e with { TrackIds = e.TrackIds.Where(ids.Contains).ToArray(), Demand = e.Demand.Where(d => d.TrackId is null || ids.Contains(d.TrackId)).ToArray() }).Where(e => e.Kind == DateExceptionKind.Off || e.TrackIds.Count > 0 || tracks.Length == 0).ToArray() }, p);
    }
    public bool PutTrack(PatternTrack track, string? next, IReadOnlyDictionary<string, TrackPosition>? phases = null)
    {
        var tracks = Current.Tracks.Where(t => t.Id != track.Id).Append(track).ToArray();
        var p = CleanPositions(tracks, Positions, previousTracks: Current.Tracks);
        var queue = p.QueueNext.ToDictionary(x => x.Key, x => x.Value); if (track.Form == TrackForm.Queue && next is not null && track.QueueWorkerIds.Contains(next)) queue[track.Id] = next;
        var map = p.Map.ToDictionary(x => x.Key, x => x.Value);
        foreach (var id in track.PatternWorkerIds)
        {
            var person = map.GetValueOrDefault(id)?.ToDictionary(x => x.Key, x => x.Value) ?? new();
            person[track.Id] = phases?.GetValueOrDefault(id) ?? person.GetValueOrDefault(track.Id) ?? new(0, 1); map[id] = person;
        }
        var candidate=Current with { Tracks = tracks, PatternVersion = Current.PatternVersion + 1 };
        if(track.Form==TrackForm.Pattern&&!patternDefaultsPrepared&&!Current.Tracks.Any(t=>t.Form==TrackForm.Pattern))candidate=WithPatternDefaults(candidate);
        var accepted=Change(candidate,new(map,queue,p.QueueDeferred));
        if(accepted&&track.Form==TrackForm.Pattern)patternDefaultsPrepared=true;
        return accepted;
    }
    public static StartPositions CleanPositions(IReadOnlyList<PatternTrack> tracks, StartPositions original, string? removed = null, IReadOnlyList<PatternTrack>? previousTracks = null, IReadOnlySet<string>? clearLeaveOnTracks = null)
    {
        string Next(PatternTrack track)
        {
            var next = original.QueueNext.GetValueOrDefault(track.Id);
            if (next is not null && track.QueueWorkerIds.Contains(next)) return next;
            var old = previousTracks?.FirstOrDefault(t => t.Id == track.Id && t.Form == TrackForm.Queue)?.QueueWorkerIds ?? [];
            int index = next is null ? -1 : old.ToList().IndexOf(next);
            if (index >= 0)
                for (int offset = 1; offset <= old.Count; offset++)
                    if (track.QueueWorkerIds.Contains(old[(index + offset) % old.Count])) return old[(index + offset) % old.Count];
            return track.QueueWorkerIds.FirstOrDefault() ?? "";
        }
        var queue = tracks.Where(t => t.Form == TrackForm.Queue).ToDictionary(t => t.Id, Next);
        var debt = tracks.Where(t => t.Form == TrackForm.Queue).ToDictionary(t => t.Id, t => (IReadOnlyList<DeferredTurn>)(original.QueueDeferred.GetValueOrDefault(t.Id)?
            .Where(d => d.WorkerId != removed && t.QueueWorkerIds.Contains(d.WorkerId))
            .Select(d=>clearLeaveOnTracks?.Contains(t.Id)==true?d.WithoutLeave():d).OfType<DeferredTurn>().ToArray() ?? []));
        var map = original.Map.Where(p => p.Key != removed).ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, TrackPosition>)p.Value.Where(x => tracks.Any(t => t.Id == x.Key && t.Form == TrackForm.Pattern && t.PatternWorkerIds.Contains(p.Key))).ToDictionary(x => x.Key, x => x.Value));
        return new(map, queue, debt);
    }
}
