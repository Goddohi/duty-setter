using System.Globalization;
using System.Text.Json;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Determinism;
using DutySetter.Domain.Holidays;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
using DutySetter.Domain.Validation;
using DutySetter.Engine;
using DutySetter.Engine.Carry;
using DutySetter.Engine.Ports;
using DutySetter.Storage;

namespace DutySetter.App.ViewModels;

public sealed class RosterViewModel
{
    private readonly SettingsViewModel settings;
    private readonly JsonStore store;
    private CancellationTokenSource? generation;
    private readonly List<ConfirmedRoster> history = [];
    private const string RecalculationName = "maintenance/recalculate.json";
    private readonly HashSet<string> invalidMonths = new(StringComparer.Ordinal);
    private string? recalculationFrom;
    private string? requestedMonth;
    private Settings? recoverySettings;
    private (Settings Source, string Month, Settings Filled)? previewCalendar;

    // Share the same in-memory calendar from queue recovery through preflight and generation.
    // Only a successfully saved new draft may persist the extra dates.
    internal Settings GenerationSettings
    {
        get
        {
            var source = settings.Current;
            if (Draft is not null || Confirmed is not null) return source;
            if (previewCalendar is { } cached && cached.Month == YearMonth && ReferenceEquals(cached.Source, source))
                return cached.Filled;
            var month = DayResolver.MonthStart(YearMonth);
            var filled = KoreanHolidayCalculator.FillMonth(source, month.Year, month.Month);
            previewCalendar = (source, YearMonth, filled);
            return filled;
        }
    }

    // The on-disk draft can differ from the evaluated view or sit behind a confirmation.
    private DraftRoster? storedDraft;
    private (string Month, IReadOnlyDictionary<string,object?> Files, ConfirmedRoster[]? RemainingHistory)? lastDeletion;
    public bool CanUndoDeletion => lastDeletion?.Month == YearMonth && Draft is null && !ReadOnly && !RecalculationRequired;
    public bool RecalculationRequired { get; private set; }
    public event Action? Changed;
    public string YearMonth { get; private set; } = DateTime.Today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public DraftRoster? Draft { get; private set; }
    internal Simple.RosterNoticeFormatter.Edit? LastEdit { get; private set; }
    public RosterCell? LastEditedCell => LastEdit?.Cell;
    public ConfirmedRoster? Confirmed { get; private set; }
    public EvaluationResult? Evaluation { get; private set; }
    public Func<StartPositions,Task<StartPositions?>>? SelectInitialPositions {get;set;}
    public IReadOnlyList<ConfirmedRoster> History => history;
    public IReadOnlyList<Violation> RetainedViolations => Confirmed?.RetainedViolations ?? [];
    public GenerationStatus? Status { get; private set; }
    public InfeasibilityReport? Report { get; private set; }
    public RecoveryResult? Recovery { get; private set; }
    public bool HasCurrentRecovery => ReferenceEquals(recoverySettings, settings.Current);
    public string? TurnSourceMonth { get; private set; }
    public StartPositions? Positions { get; private set; }
    public bool PositionsConfirmed { get; private set; }
    public IReadOnlySet<string> ReviewQueueIds {get;private set;}=new HashSet<string>();
    public bool NeedsStartBasisReview=>ReviewQueueIds.Count>0;
    public bool Busy { get; private set; }
    public bool Generating => generation is not null;
    public bool ReadOnly { get; private set; }
    public string Message { get; private set; } = "달을 선택하고 근무표를 만들어 주세요.";
    public Func<string, bool> Confirm { get; set; } = _ => false;
    // Test-only injection points, deliberately absent from the UI.
    public IFairnessSolver? Solver { get; set; }
    public SearchBudget? Budget { get; set; }
    public Func<GenerateInput, IFairnessSolver?, CancellationToken, GenerateResult> GenerateOperation { get; set; } = Generator.Generate;
    public RosterViewModel(SettingsViewModel settings) { this.settings = settings; store = new(settings.Root); }
    public static int DefaultSeed(string month, int version) => unchecked((int)StableHash.Compute(month + ":" + version.ToString(CultureInfo.InvariantCulture)));
    private static string DraftPath(string month) => $"drafts/{month}.json";
    private static string ConfirmedPath(string month) => $"confirmed/{month}.json";
    private Dictionary<string,object?> ExpectedMonth() => new()
    {
        [DraftPath(YearMonth)] = storedDraft,
        [ConfirmedPath(YearMonth)] = Confirmed
    };

    private void RequireReadable<T>(StoreRead<T> read)
    {
        if (!read.ReadOnly) return;
        if (read.SharingViolation)
            throw new IOException("파일이 잠겨 있습니다. 잠금이 풀린 뒤 다시 시도해 주세요.");
        ReadOnly = true;
        throw new InvalidOperationException(read.Message);
    }

    public void Inform(string message) { Message = message; Changed?.Invoke(); }
    private static bool ValidMonth(string month) => DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d.Year is >= 2000 and <= 2099;
    private async Task LoadHistoryAsync(string? throughMonth = null, CancellationToken ct = default)
    {
        var directory = Path.Combine(store.Root, "confirmed");
        var loaded = new List<ConfirmedRoster>();
        invalidMonths.Clear();
        var files = Directory.Exists(directory) ? Directory.EnumerateFiles(directory, "*.json") : [];
        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            var month = Path.GetFileNameWithoutExtension(file);
            if (throughMonth is not null && string.CompareOrdinal(month, throughMonth) > 0)
            {
                // More distant months are only used for notices during a draft refresh.
                if (history.Find(h => h.YearMonth == month) is { } cached) loaded.Add(cached);
                continue;
            }
            var read = await store.LoadAsync<ConfirmedRoster>("confirmed/" + Path.GetFileName(file), ct);
            // Only a draft refresh has a cutoff (the following month). Generation retries
            // that file before assignment. Full approval and replacement require every file.
            if (read.SharingViolation && month == throughMonth) continue;
            if (read.InvalidDocument) { invalidMonths.Add(month); continue; }
            RequireReadable(read);
            if (read.Value is { } value) loaded.Add(value);
        }
        history.Clear();
        history.AddRange(loaded);
    }

    public Task<bool> OpenMonthAsync(string month) => OpenMonthAsync(month, forGeneration: false);
    public Task<bool> RefreshForGenerationAsync() => OpenMonthAsync(YearMonth, forGeneration: true);

    private async Task<bool> OpenMonthAsync(string month, bool forGeneration)
    {
        if (Busy) return false;
        if (!ValidMonth(month)) { Inform("생성 연월은 2000-01–2099-12에서 골라 주세요."); return false; }
        Busy = true; Changed?.Invoke();
        try
        {
            requestedMonth = month;
            ReadOnly = settings.ReadOnly;
            await store.RecoverBatchAsync();
            var pending = await store.LoadAsync<RecalculationRequest>(RecalculationName);
            RequireReadable(pending);
            recalculationFrom = pending.Value?.FromMonth; RecalculationRequired = recalculationFrom is not null;
            if (RecalculationRequired) await RecalculateFollowingAsync();
            else
            {
                await LoadHistoryAsync(forGeneration ? EngineContext.Month(DayResolver.MonthStart(month).AddMonths(1)) : null);
                if (forGeneration && history.Any(h => h.YearMonth == month)) await LoadHistoryAsync();
            }
            var confirmed = history.FirstOrDefault(h => h.YearMonth == month);
            var read = await store.LoadAsync<DraftRoster>(DraftPath(month));
            if (invalidMonths.Contains(month) || read.InvalidDocument)
            {
                YearMonth = month;
                ReadOnly = true;
                Confirmed = null; Draft = storedDraft = null; Evaluation = null; Recovery = null;
                Report = null; Status = null; LastEdit = null;
                recoverySettings = null; Positions = null; PositionsConfirmed = false; TurnSourceMonth = null;
                Inform($"{month} 근무표의 연월, 버전 또는 필수 항목이 올바르지 않습니다. 원본을 보존합니다.");
                return false;
            }
            RequireReadable(read);
            var opened = confirmed is null ? read.Value : AsDraft(confirmed);
            var previousDraft = forGeneration && confirmed is null && Confirmed is null && YearMonth == month ? Draft : null;
            var previousEvaluation = Evaluation;
            (DraftRoster Draft,EvaluationResult Evaluation)? evaluated = opened is null ? null : await Task.Run(() =>
            {
                var result = RosterReview.Evaluate(opened, history).Evaluation;
                if(previousDraft is not null && previousEvaluation is not null &&
                    previousDraft.Cells.SequenceEqual(opened.Cells) &&
                    SameStoredValue(previousDraft, opened) && SameStoredValue(previousEvaluation, result))
                    return (Draft:previousDraft, Evaluation:previousEvaluation);
                Simple.RosterGuidance.Prepare(opened);
                return (Draft:opened, Evaluation:result);
            });
            if (lastDeletion?.Month != month || opened is not null) lastDeletion = null;
            YearMonth = month; Confirmed = confirmed;
            if (previousDraft is null || !ReferenceEquals(previousDraft, evaluated?.Draft)) LastEdit = null;
            storedDraft = read.Value;
            Draft = evaluated?.Draft;
            Evaluation = evaluated?.Evaluation;
            Report = null; Status = null;
            var original = settings.Current;
            var current = GenerationSettings;
            var configured = settings.Positions;
            Recovery = await Task.Run(() => QueueStateRecovery.Recover(month, current, Prior()));
            Positions = Recovery.Suggested; PositionsConfirmed = !Recovery.NeedsConfirmation;
            // Confirmation severity is independent of configured starting positions.
            // Reuse history only for a matching queue; new queues retain their saved baseline.
            var previousMonth=DayResolver.MonthStart(month).AddMonths(-1).ToString("yyyy-MM",CultureInfo.InvariantCulture);
            var source=Prior().SingleOrDefault(h=>h.YearMonth==previousMonth);
            if(current.Mode==ScheduleMode.Sequential&&source?.Snapshot.Settings.Mode==ScheduleMode.Fairness)
                source=Prior().Where(h=>h.Snapshot.Settings.Mode==ScheduleMode.Sequential).OrderBy(h=>h.YearMonth,StringComparer.Ordinal).LastOrDefault();
            TurnSourceMonth = source?.YearMonth;
            var comparison=source??Prior().OrderBy(h=>h.YearMonth,StringComparer.Ordinal).LastOrDefault();
            ReviewQueueIds=comparison is null?new HashSet<string>():current.Tracks.Where(t=>t.Form==TrackForm.Queue&&!Simple.SimpleStartPolicy.Corresponds(comparison.Snapshot.Settings,current,t)).Select(t=>t.Id).ToHashSet();
            if(NeedsStartBasisReview)PositionsConfirmed=false;
            if(source is null)Positions=MergeSuggestions(Positions,configured);
            else {var next=Positions.QueueNext.ToDictionary(p=>p.Key,p=>p.Value);foreach(var track in current.Tracks.Where(t=>t.Form==TrackForm.Queue))
                if((ReviewQueueIds.Contains(track.Id)&&Draft is not null&&Simple.SimpleStartPolicy.Corresponds(Draft.Snapshot.Settings,current,track)||!source.Snapshot.Settings.Tracks.Any(t=>t.Id==track.Id&&t.Form==TrackForm.Queue&&t.QueueWorkerIds.Count>0))&&configured.QueueNext.TryGetValue(track.Id,out var savedNext)&&track.QueueWorkerIds.Contains(savedNext))next[track.Id]=savedNext;
                Positions=Positions with {QueueNext=next};}
            recoverySettings = original;
            Message = confirmed is not null ? "확정됨 · 보관한 입력과 위반을 표시합니다." : Draft is not null ? "저장한 초안입니다." : "시작 차례를 확인한 뒤 만들어 주세요.";
            if (invalidMonths.Count > 0)
                Message += $" {string.Join(", ", invalidMonths)} 확정본을 이력에서 제외하고 원본을 보존합니다.";
            return true;
        }
        catch (Exception ex) when (StorageError(ex))
        {
            RecalculationRequired |= store.HasPendingBatch || File.Exists(Path.Combine(store.Root, RecalculationName));
            if (RecalculationRequired) Evaluation = null; // Never present stale opening ledgers as a valid current evaluation.
            Inform((RecalculationRequired ? "재계산 필요 · 복구 재시도를 눌러 주세요. " : "근무표를 열지 못했습니다. 원본을 보존합니다. ") + ex.Message); return false;
        }
        finally { Busy = false; Changed?.Invoke(); }
    }
    private static bool SameStoredValue<T>(T before,T after) =>
        JsonSerializer.SerializeToUtf8Bytes(before,JsonStore.Options).AsSpan()
            .SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(after,JsonStore.Options));

    private StartPositions MergeSuggestions(StartPositions recovered, StartPositions configured) => new(
        recovered.Map.ToDictionary(p => p.Key, p => configured.Map.GetValueOrDefault(p.Key) ?? p.Value),
        recovered.QueueNext.ToDictionary(p => p.Key, p => configured.QueueNext.GetValueOrDefault(p.Key) ?? p.Value), recovered.QueueDeferred);
    private ConfirmedRoster[] Prior() => history.Where(h => string.CompareOrdinal(h.YearMonth, YearMonth) < 0).ToArray();
    public bool AcceptPositions(StartPositions positions)
    {
        if (Busy || ReadOnly) return false;
        var issues = SettingsValidator.ValidatePositions(GenerationSettings, positions, YearMonth);
        if (issues.Count > 0) { Inform(string.Join("\n", issues.Select(i => i.MessageKo))); return false; }
        Positions = positions; PositionsConfirmed = true; Inform("다음 차례·지난달 빠진 차례·패턴 위치를 확인했습니다."); return true;
    }
    public void Cancel() { generation?.Cancel(); }
    public async Task<bool> SaveOutputAsync(OutputOptions options)
    {
        if (Busy || ReadOnly || RecalculationRequired || Draft is null) return false;
        try { options = DutySetter.Output.OutputModel.Normalize(options); }
        catch (ArgumentException ex) { Inform(ex.Message); return false; }
        Busy = true; Changed?.Invoke();
        try
        {
            if (Confirmed is { } original)
            {
                var updated = original with { Output = options };
                await store.SaveReviewedBatchAsync(new Dictionary<string, object?> { [ConfirmedPath(YearMonth)] = updated }, ExpectedMonth());
                Confirmed = updated; Draft = AsDraft(updated);
                var index = history.FindIndex(h => h.YearMonth == YearMonth); if (index >= 0) history[index] = updated;
            }
            else
            {
                var updated = Draft with { Output = options };
                await store.SaveReviewedBatchAsync(new Dictionary<string, object?> { [DraftPath(YearMonth)] = updated }, ExpectedMonth());
                storedDraft = Draft = updated;
            }
            Inform("이 달의 제목·색상·출력 형태를 저장했습니다."); return true;
        }
        catch (Exception ex) when (StorageError(ex)) { RecalculationRequired |= store.HasPendingBatch; Inform("출력 설정을 저장하지 못했습니다. 원본은 유지됩니다. " + ex.Message); return false; }
        finally { Busy = false; Changed?.Invoke(); }
    }
    public async Task<bool> GenerateAsync(bool different = false, StartPositions? thisRun = null, StartPositions? saveOpening = null)
    {
        if (Busy || ReadOnly || settings.ReadOnly || RecalculationRequired) return false;
        if (settings.Dirty && !await settings.SaveAsync()) { Inform(settings.Message); return false; }
        if (Recovery is null) { if (!await OpenMonthAsync(YearMonth)) return false; }
        if (!PositionsConfirmed && thisRun is null) { Inform("다음 차례와 지난달 빠진 차례 또는 패턴 시작 위치를 확인해 주세요."); return false; }
        var calendar = GenerationSettings;
        var pending = saveOpening is not null ? settings.PrepareSnapshot(settings.SaveTransform(calendar), saveOpening)
            : ReferenceEquals(calendar, settings.Current) ? null : settings.PrepareSnapshot(calendar, settings.Positions);
        var generationSettings = pending?.Settings ?? calendar;
        var dateLocks=Draft?.Cells.Where(c=>c.IsDateLocked).ToArray()??[];
        var start = new Simple.MonthlyQueueBasis(generationSettings, YearMonth,dateLocks).Resolve(thisRun ?? Positions!,preserveLeaveTurns:true);
        if (thisRun is not null)
        {
            var issues = SettingsValidator.ValidatePositions(generationSettings, start, YearMonth);
            if (issues.Count > 0) { Inform(string.Join("\n", issues.Select(i => i.MessageKo))); return false; }
        }
        if(Draft is { } current&&dateLocks.Length>0)
        {
            var settingsForGeneration=Simple.SimpleSettingsMapper.ForSimpleMode(generationSettings);
            if(!DateLockUnits(dateLocks,current.Snapshot.Settings).SetEquals(DateLockUnits(dateLocks,settingsForGeneration)))
            {
                Inform("같이 근무 짝이 바뀐 확정 칸이 있습니다. 칸의 확정을 해제한 뒤 다시 만들기를 눌러 주세요.");
                return false;
            }
        }
        int lockedSeats=Draft is null?0:SharedSeats.Group(dateLocks,Draft.Snapshot.Settings).Count;
        var seed = different && Draft is not null ? unchecked(Draft.Snapshot.Seed + 1) : DefaultSeed(YearMonth, generationSettings.SettingsVersion);
        Busy = true; generation = new(); var ct = generation.Token; Inform("근무표 생성 중… 취소할 수 있습니다.");
        try
        {
            var prior = Prior();
            var input = new GenerateInput(YearMonth, generationSettings, start, prior, seed, Budget){DateLocks=dateLocks};
            var before = Draft;
            var nextMonth = EngineContext.Month(DayResolver.MonthStart(YearMonth).AddMonths(1));
            // A start-position dialog may have been open since the refresh.
            var readNext = await store.LoadAfterRecoveryAsync<ConfirmedRoster>(ConfirmedPath(nextMonth), ct);
            bool boundaryLocked = readNext.SharingViolation && Confirmed is null;
            if (readNext.ReadOnly && !boundaryLocked) throw new InvalidOperationException(readNext.Message);
            var nextConfirmed = readNext.Value;
            history.RemoveAll(h => h.YearMonth == nextMonth);
            if (nextConfirmed is not null) history.Add(nextConfirmed);
            bool replacesConfirmation = Confirmed is not null;
            var expected = ExpectedMonth();
            if (pending is not null) expected["configuration.json"] = settings.StoredSnapshot;
            var reviewedHistory = replacesConfirmation ? history.ToArray() : null;
            var (result, preview) = await Task.Run(() =>
            {
                var generated = GenerateOperation(input, Solver, ct);
                if (nextConfirmed is not null)
                    generated = FollowingBoundary.Protect(generated, nextConfirmed, prior, ct);
                if (generated.Draft is not { } draft) return (generated, (string?)null);
                Simple.RosterGuidance.Prepare(draft);
                return (generated, before is null ? null : Simple.RegenerationPreview.Confirmation(
                    before, draft, replacesConfirmation, prior, lockedSeats, ct));
            }, ct);
            ct.ThrowIfCancellationRequested();
            if (result.Draft is null) { Status = result.Status; Report = result.Report; Inform(string.Join("\n", result.Issues.Select(i => i.FieldPath + ": " + i.MessageKo))); return false; }
            if(dateLocks.Any(held=>!result.Draft.Cells.Any(c=>c.IsDateLocked&&c.Date==held.Date&&c.TrackId==held.TrackId&&
                c.ShiftTypeId==held.ShiftTypeId&&c.WorkerId==held.WorkerId)))
            {
                Inform("확정한 칸을 유지할 수 없어 이전 근무표를 보존했습니다.");return false;
            }
            if (preview is not null && !Confirm(preview))
            {
                Inform("다시 만들기를 취소했습니다. 기존 근무표를 유지했습니다.");
                return false;
            }
            ct.ThrowIfCancellationRequested();
            if (replacesConfirmation && preview is null)
            {
                Inform("배정과 다음 차례가 같아 기존 확정본을 유지했습니다.");
                return true;
            }
            var changes = new Dictionary<string, object?> { [DraftPath(YearMonth)] = result.Draft };
            if (pending is not null) changes["configuration.json"] = pending;
            IReadOnlyList<ConfirmedRoster> following = [];
            if (replacesConfirmation)
            {
                var nextHistory = reviewedHistory!.Where(h => h.YearMonth != YearMonth).ToList();
                following = await ComputeFollowingAsync(nextHistory, YearMonth, ct);
                changes[ConfirmedPath(YearMonth)] = null;
                foreach (var updated in following) changes[ConfirmedPath(updated.YearMonth)] = updated;
            }
            // Ordinary drafts do not rewrite later months. Only recheck the adjacent
            // confirmation used by the preview, unless that file was already locked.
            else if (preview is not null && !boundaryLocked)
                expected[ConfirmedPath(nextMonth)] = nextConfirmed;
            await store.SaveReviewedBatchAsync(changes, expected, ct, reviewedHistory);
            Status = result.Status; Report = result.Report;
            lastDeletion = null;
            LastEdit = null; Confirmed = null; storedDraft = Draft = result.Draft; Evaluation = result.Evaluation;
            if (pending is not null)
            {
                settings.ApplySnapshot(pending);
                recoverySettings = settings.Current;
                if (saveOpening is not null) Positions = thisRun ?? pending.OpeningPositions;
                PositionsConfirmed = true;
            }
            history.RemoveAll(h => h.YearMonth == YearMonth);
            foreach (var updated in following) history[history.FindIndex(h => h.YearMonth == updated.YearMonth)] = updated;
            Inform((boundaryLocked ? "다음 달 확정본이 잠겨 월 경계를 확인하지 못했습니다. 확정 전에 다시 확인합니다. " : "") +
                Simple.RosterGuidance.Summary(result.Draft!,result.Evaluation?.Violations??[]) + (replacesConfirmation ? FollowingMessage() : ""));
            return true;
        }
        catch (StoreConflictException ex)
        {
            if (pending is not null && !settings.Dirty) await settings.LoadAsync();
            Inform(Draft is null ? ex.Message :
                "다른 창에서 변경해 저장하지 않았습니다. ‘다시 만들기’를 눌러 최신 내용으로 미리보기를 다시 확인해 주세요.");
            return false;
        }
        catch (OperationCanceledException) { Status = GenerationStatus.CANCELLED; Inform("생성을 취소했습니다. 이전 초안·확정본은 그대로 유지됩니다."); return false; }
        catch (Exception ex) when (StorageError(ex))
        {
            RecalculationRequired |= store.HasPendingBatch;
            Inform("초안을 저장하지 못했습니다. " + (store.HasPendingBatch ? "저장 복구 재시도가 필요합니다. " : "직전 초안·확정본을 복원했습니다. ") + ex.Message); return false;
        }
        finally { generation.Dispose(); generation = null; Busy = false; Changed?.Invoke(); }
    }

    private static HashSet<(DateOnly Date,string? Track,string? Shift,string Members)> DateLockUnits(IReadOnlyList<RosterCell> cells,Settings settings) =>
        SharedSeats.Group(cells,settings).Select(unit=>(unit[0].Date,unit[0].TrackId,unit[0].ShiftTypeId,
            string.Join("|",unit.Select(c=>c.WorkerId).Order(StringComparer.Ordinal)))).ToHashSet();
    public async Task<bool> EditAsync(RosterCell? before, RosterCell? after)
    {
        if (Busy || ReadOnly || RecalculationRequired || Confirmed is not null || Draft is null) return false;
        if (after is not null && (after.Date.ToString("yyyy-MM", CultureInfo.InvariantCulture) != YearMonth ||
            after.WorkerId is { } id && !Draft.Snapshot.Settings.Workers.Any(w => w.Id == id) ||
            after.ShiftTypeId is { } shift && !Draft.Snapshot.Settings.ShiftTypes.Any(s => s.Id == shift))) { Inform("이 달의 등록된 사람과 근무 유형을 선택해 주세요."); return false; }
        var cells = Draft.Cells.ToList();
        IReadOnlyList<RosterCell> previous=[];
        if(before is not null)
        {
            var unit=SharedSeats.Group(cells,Draft.Snapshot.Settings).FirstOrDefault(group=>group.Contains(before));
            if(unit is null)return false;
            if(unit.Any(cell=>cell.IsDateLocked)){Inform("이 칸의 확정을 해제한 뒤 담당자를 바꿔 주세요.");return false;}
            previous=unit;
            foreach(var member in unit)cells.Remove(member);
        }
        if (after is { State: CellState.Shift } && cells.Any(c => c.State == CellState.Shift && c.Date == after.Date && c.WorkerId == after.WorkerId && c.ShiftTypeId == after.ShiftTypeId))
        { Inform("같은 날짜·사람·유형의 근무는 중복 입력할 수 없습니다."); return false; }
        string? partner=after is {State:CellState.Shift,WorkerId:{ } person}?
            SharedSeats.Partner(Draft.Snapshot.Settings,after.Date,person):null;
        var workerIds=partner is null?new[]{after?.WorkerId}:new[]{after?.WorkerId,partner};
        bool sameSeat=before is {State:CellState.Shift}&&after is {State:CellState.Shift}&&
            before.Date==after.Date&&before.TrackId==after.TrackId&&before.ShiftTypeId==after.ShiftTypeId&&
            previous.Select(c=>c.WorkerId).ToHashSet().SetEquals(workerIds);
        RosterCell Edited(RosterCell cell,string? id)
        {
            var old=sameSeat?previous.First(c=>c.WorkerId==id):null;
            return cell with {WorkerId=id,Origin=CellOrigin.Manual,IsFixedWeekday=old?.IsFixedWeekday==true,
                FixedReplacementFor=old?.FixedReplacementFor,FulfillsDeferredTurn=old?.FulfillsDeferredTurn==true};
        }
        var editedCell=after is null?null:Edited(after,after.WorkerId);
        if(editedCell is { } edited&&partner is not null)
        {
            if(cells.Any(c=>c.Date==edited.Date&&c.WorkerId==partner&&c.ShiftTypeId==edited.ShiftTypeId)){Inform("함께 근무할 상대가 이미 같은 근무에 배정되어 있습니다.");return false;}
            cells.Add(Edited(edited,partner));
        }
        if(editedCell is not null)cells.Add(editedCell);
        return await SaveEditedAsync(Draft with { Cells = cells.OrderBy(c => c.Date).ThenBy(c => c.WorkerId, StringComparer.Ordinal).ThenBy(c => c.ShiftTypeId, StringComparer.Ordinal).ToArray() }, edited: editedCell ?? before);
    }

    public Task<bool> SetDateLockAsync(RosterCell selected,bool locked)
    {
        if(Busy||ReadOnly||RecalculationRequired||Confirmed is not null||Draft is not { } draft||selected.State!=CellState.Shift)
            return Task.FromResult(false);
        var unit=SharedSeats.Group(draft.Cells.Where(cell=>cell.Date==selected.Date),draft.Snapshot.Settings)
            .FirstOrDefault(cells=>cells.Contains(selected));
        if(unit is null)return Task.FromResult(false);
        var updated=RosterReview.ChangeDateLock(draft,unit,locked,Prior());
        var edited=updated.Cells.First(cell=>cell.Date==selected.Date&&cell.TrackId==selected.TrackId&&
            cell.ShiftTypeId==selected.ShiftTypeId&&cell.WorkerId==selected.WorkerId);
        return SaveEditedAsync(updated, edited: edited);
    }
    public async Task<bool> ApplyCurrentSettingsAsync()
    {
        if (Busy || ReadOnly || RecalculationRequired || Confirmed is not null || Draft is null) return false;
        if (settings.Dirty && !await settings.SaveAsync()) return false;
        if (!Confirm("칸은 유지하고 현재 설정을 적용해 다시 평가할까요?")) return false;
        return await SaveEditedAsync(Draft, settings.Current, true);
    }
    private async Task<bool> SaveEditedAsync(DraftRoster candidate, Settings? current = null, bool rebase = false, RosterCell? edited = null)
    {
        Busy = true; Changed?.Invoke();
        var previousDraft = Draft; var previousEvaluation = Evaluation; var previousEdit = LastEdit;
        try
        {
            var dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;
            var prior=Prior();
            var expected=ExpectedMonth();
            var path=DraftPath(YearMonth);
            var reviewed = await Task.Run(async () => {
                var result=RosterReview.Evaluate(candidate,prior,current,rebase);Simple.RosterGuidance.Prepare(result.Draft);
                var edit = edited is null ? null : new Simple.RosterNoticeFormatter.Edit(edited,
                    previousEvaluation?.Violations ?? [], result.Evaluation.Violations);
                // Publish the changed cells and warnings before queued layout work. Durable saving
                // still follows below and a storage failure restores the previous draft.
                await dispatcher.InvokeAsync(()=>{
                    Draft=result.Draft;Evaluation=result.Evaluation;LastEdit=edit;Report=null;
                    // Announce the save outcome once, keeping the live region free for the edit.
                    Changed?.Invoke();
                },System.Windows.Threading.DispatcherPriority.Send);
                // Let WPF process the edit before allocating the serialized before-images.
                await dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                // Stay off the dispatcher for the file lock, JSON comparison, journal and write.
                // Complete the operation only after the same reviewed draft is durable.
                await store.SaveReviewedBatchAsync(new Dictionary<string, object?> { [path] = result.Draft }, expected);
                return result;
            });
            storedDraft = reviewed.Draft;
            Inform("수정한 초안을 저장했습니다. 위반이 있어도 확인 후 확정할 수 있습니다."); return true;
        }
        catch (Exception ex) when (StorageError(ex)) { Draft = previousDraft; Evaluation = previousEvaluation; LastEdit = previousEdit; RecalculationRequired |= store.HasPendingBatch; Inform("수정을 저장하지 못했습니다. " + (store.HasPendingBatch ? "저장 복구 재시도가 필요합니다. " : "직전 저장본으로 돌아갔습니다. ") + ex.Message); return false; }
        finally { Busy = false; Changed?.Invoke(); }
    }
    public async Task<bool> ConfirmAsync(CancellationToken ct = default)
    {
        if (Busy || ReadOnly || RecalculationRequired || Draft is null || Confirmed is not null) return false;
        Busy = true; Changed?.Invoke();
        try
        {
            var draft=Draft;
            await LoadHistoryAsync(ct: ct);
            if (history.Any(h => h.YearMonth == YearMonth))
                throw new InvalidOperationException("다른 창에서 이미 확정했습니다. 이 달을 다시 불러와 주세요.");
            var prior=Prior();
            var reviewed = await Task.Run(() => RosterReview.Evaluate(
                RosterReview.RecalculateTurns(draft, prior, ct), prior, rebase: true), ct);
            var d = reviewed.Draft;
            var violations = reviewed.Evaluation.Violations;
            var value = new ConfirmedRoster(d.YearMonth, d.Cells, d.Snapshot, d.EndPositions, d.Baselines, d.TurnEvents, violations, d.Output);
            var impact = new List<string>();
            await ComputeFollowingAsync([..history, value], YearMonth, ct, impact);
            ct.ThrowIfCancellationRequested();
            if (!Confirm(Simple.RosterNoticeFormatter.Confirmation(d, violations, impact, LastEdit))) return false;
            var request = await SaveConfirmationChangeAsync(new() { [ConfirmedPath(YearMonth)] = value }, ct);
            recalculationFrom = request.FromMonth; RecalculationRequired = true; Draft=d; Confirmed = value; Evaluation = reviewed.Evaluation; LastEdit = null;
            history.RemoveAll(h => h.YearMonth == YearMonth); history.Add(value);
            await RecalculateFollowingAsync(ct); Inform("확정했습니다." + FollowingMessage()); return true;
        }
        catch (Exception ex) when (StorageError(ex) || ex is OperationCanceledException) { RecalculationRequired |= store.HasPendingBatch; Inform((RecalculationRequired ? "재계산 필요 · 저장된 상태의 복구 재시도를 눌러 주세요. " : "확정을 저장하지 못했습니다. ") + ex.Message); return false; }
        finally { Busy = false; Changed?.Invoke(); }
    }
    public async Task<bool> DeleteMonthAsync(Func<string, Task<bool>> confirm)
    {
        if (Busy || ReadOnly || settings.ReadOnly || RecalculationRequired || Draft is null) return false;
        var month = YearMonth;
        var draft = Draft;
        var confirmed = Confirmed;
        var expected = ExpectedMonth();
        var message = $"이 달의 {(confirmed is null ? "초안" : "확정본")}과 배정, 칸 확정, 월 확정 상태를 모두 지웁니다.\n명단과 근무 설정은 유지됩니다.\n지우기 전에 시각이 표시된 백업을 남깁니다. 최근 20건을 보관합니다.";
        if (confirmed is not null && history.Any(h => string.CompareOrdinal(h.YearMonth, month) > 0))
            message += "\n\n이후 달의 확정본은 그대로 유지되며, 각 달은 저장된 시작 차례를 씁니다.";
        if (!await confirm(message) || Busy || ReadOnly || settings.ReadOnly || RecalculationRequired ||
            !ReferenceEquals(Draft, draft) || !ReferenceEquals(Confirmed, confirmed) || YearMonth != month) return false;

        Busy = true;
        Changed?.Invoke();
        try
        {
            // Reinstating a confirmation is safe only against the history it was removed from.
            var reviewed = confirmed is null ? null : history.ToArray();
            await store.DeleteMonthAsync(month, expected, reviewedHistory: reviewed);
            lastDeletion = (month, expected, reviewed?.Where(h => h.YearMonth != month).ToArray());
            storedDraft = null;
            history.RemoveAll(h => h.YearMonth == month);
            Confirmed = null;
            Draft = null;
            Evaluation = null;
            LastEdit = null;
            Report = null;
            Status = null;
            Recovery = null;
            recoverySettings = null;
            Positions = null;
            PositionsConfirmed = false;
        }
        catch (Exception ex) when (StorageError(ex))
        {
            RecalculationRequired |= store.HasPendingBatch;
            Inform("근무표를 지우지 못했습니다. " + (RecalculationRequired ? "저장 복구 재시도가 필요합니다. " : "기존 근무표를 유지했습니다. ") + ex.Message);
            return false;
        }
        finally { Busy = false; Changed?.Invoke(); }
        if (await OpenMonthAsync(month)) Inform("이 달의 근무표를 지웠습니다. 새 근무표를 만들 수 있습니다.");
        return true;
    }

    public async Task<bool> UndoDeletionAsync()
    {
        if (Busy || settings.ReadOnly || !CanUndoDeletion || lastDeletion is not { } deleted) return false;
        Busy = true;
        Changed?.Invoke();
        try
        {
            await store.RestoreMissingMonthAsync(deleted.Files, deleted.RemainingHistory);
            lastDeletion = null;
        }
        catch (Exception ex) when (StorageError(ex))
        {
            RecalculationRequired |= store.HasPendingBatch;
            Inform("지우기를 되돌리지 못했습니다. " + ex.Message);
            return false;
        }
        finally { Busy = false; Changed?.Invoke(); }
        if (!await OpenMonthAsync(deleted.Month)) return false;
        Inform("지우기 전의 근무표를 복원했습니다.");
        return true;
    }

    public async Task<bool> UnconfirmAsync(CancellationToken ct = default)
    {
        if (Busy || ReadOnly || RecalculationRequired || Confirmed is null || Draft is null) return false;
        if (!Confirm("확정을 해제하고 초안으로 바꿀까요?" + FollowingMessage())) return false;
        Busy = true; Changed?.Invoke();
        try
        {
            var request = await SaveConfirmationChangeAsync(new()
            {
                [DraftPath(YearMonth)] = Draft, [ConfirmedPath(YearMonth)] = null
            }, ct);
            recalculationFrom = request.FromMonth; RecalculationRequired = true; storedDraft = Draft; Confirmed = null;
            history.RemoveAll(h => h.YearMonth == YearMonth); await RecalculateFollowingAsync(ct);
            Inform("확정을 해제했습니다." + FollowingMessage()); return true;
        }
        catch (Exception ex) when (StorageError(ex) || ex is OperationCanceledException) { RecalculationRequired |= store.HasPendingBatch; Inform((RecalculationRequired ? "재계산 필요 · 저장된 상태의 복구 재시도를 눌러 주세요. " : "확정 해제를 저장하지 못했습니다. ") + ex.Message); return false; }
        finally { Busy = false; Changed?.Invoke(); }
    }
    private string FollowingMessage()
    {
        var later = history.Where(h => string.CompareOrdinal(h.YearMonth, YearMonth) > 0)
            .OrderBy(h => h.YearMonth, StringComparer.Ordinal)
            .Select(h => DayResolver.MonthStart(h.YearMonth).ToString("yyyy년 M월")).ToArray();
        return later.Length == 0 ? "\n이후에 확정한 근무표가 없습니다." :
            $"\n{string.Join(", ", later)}의 확정된 배정은 그대로 유지됩니다." +
            "\n휴무일과 누적 근무 횟수를 다시 계산하면 경고가 달라질 수 있습니다.";
    }
    public Task<bool> RetryRecalculationAsync() => OpenMonthAsync(requestedMonth ?? YearMonth);
    private async Task<RecalculationRequest> SaveConfirmationChangeAsync(Dictionary<string,object?> changes, CancellationToken ct)
    {
        var pending = await store.LoadAsync<RecalculationRequest>(RecalculationName, ct);
        if (pending.ReadOnly) throw new InvalidOperationException(pending.Message);
        var from = pending.Value is { } old && string.CompareOrdinal(old.FromMonth, YearMonth) < 0 ? old.FromMonth : YearMonth;
        var request = new RecalculationRequest(1, from);
        var expected = ExpectedMonth();
        expected[RecalculationName] = pending.Value;
        changes[RecalculationName] = request;
        await store.SaveReviewedBatchAsync(changes, expected, ct, history);
        return request;
    }
    private static async Task<IReadOnlyList<ConfirmedRoster>> ComputeFollowingAsync(IReadOnlyList<ConfirmedRoster> source, string from, CancellationToken ct,
        List<string>? impact = null)
    {
        var working = source.ToList(); var updatedMonths = new List<ConfirmedRoster>();
        foreach (var old in source.Where(h => string.CompareOrdinal(h.YearMonth, from) > 0).OrderBy(h => h.YearMonth, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var reviewed = await Task.Run(() => RosterReview.Evaluate(AsDraft(old), working, rebase: true), ct);
            if (impact is not null)
            {
                // Compare against the current evaluation, not the retained warnings at first confirmation.
                var baseline = await Task.Run(() => RosterReview.Evaluate(AsDraft(old), source.Where(h => h.YearMonth != from).ToArray()), ct);
                // The same spread can be displayed with higher cumulative totals and a different caption.
                // Compare the rule result before adding period labels or looking up names.
                static string Key(Violation v) => $"{v.RuleId}|{v.MessageKo}|{string.Join(',',v.WorkerIds)}|{string.Join(',',v.Dates)}|{string.Join(',',v.Cells)}";
                var previous = baseline.Evaluation.Violations.Select(Key).ToHashSet();
                var added = reviewed.Evaluation.Violations.Where(v => !previous.Contains(Key(v)))
                    .Select(v => Simple.RosterNoticeFormatter.Message(reviewed.Draft, v)).ToArray();
                if (added.Length > 0)
                {
                    var date = DayResolver.MonthStart(old.YearMonth);
                    impact.Add($"{date.Year}년 {date.Month}월(확정)에 새 경고 {added.Length}건\n" + string.Join("\n", added.Select(m => "• " + m)));
                }
            }
            // Cells, historical input settings and retained violations are deliberately unchanged.
            var updated = old with { Baselines = reviewed.Draft.Baselines, Snapshot = reviewed.Draft.Snapshot };
            working[working.FindIndex(h => h.YearMonth == old.YearMonth)] = updated; updatedMonths.Add(updated);
        }
        ct.ThrowIfCancellationRequested(); return updatedMonths;
    }
    private async Task RecalculateFollowingAsync(CancellationToken ct = default)
    {
        await LoadHistoryAsync(ct: ct);
        var from = recalculationFrom ?? YearMonth;
        var following = await ComputeFollowingAsync(history, from, ct);
        // The ledger updates and completion marker must agree on the same history.
        // Leave the request intact if another window changed it or any write fails.
        var changes = new Dictionary<string,object?>();
        foreach (var updated in following) changes[ConfirmedPath(updated.YearMonth)] = updated;
        changes[RecalculationName] = null;
        var expected = new Dictionary<string,object?> { [RecalculationName] = new RecalculationRequest(1, from) };
        await store.SaveReviewedBatchAsync(changes, expected, ct, history);
        foreach (var updated in following)
            history[history.FindIndex(h => h.YearMonth == updated.YearMonth)] = updated;
        recalculationFrom = null; RecalculationRequired = false;
    }
    public static DraftRoster AsDraft(ConfirmedRoster c) => new(c.YearMonth, c.Cells, c.Snapshot, c.EndPositions, c.Baselines, c.TurnEvents, c.Output);
    private static bool StorageError(Exception ex) => ex is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException;
}
