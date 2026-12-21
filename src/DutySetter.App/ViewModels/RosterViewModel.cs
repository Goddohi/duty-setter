using System.Globalization;
using System.Text.Json;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Determinism;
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
    private sealed record RecalculationRequest(int SchemaVersion, string FromMonth);
    private string? recalculationFrom;
    private string? requestedMonth;
    private Settings? recoverySettings;
    public bool RecalculationRequired { get; private set; }
    public event Action? Changed;
    public string YearMonth { get; private set; } = DateTime.Today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public DraftRoster? Draft { get; private set; }
    public RosterCell? LastEditedCell { get; private set; }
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
    public void Inform(string message) { Message = message; Changed?.Invoke(); }
    private static bool ValidMonth(string month) => DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d.Year is >= 2000 and <= 2099;
    private async Task LoadHistoryAsync(string? throughMonth = null, CancellationToken ct = default)
    {
        var directory = Path.Combine(store.Root, "confirmed");
        var loaded = new List<ConfirmedRoster>();
        var files = Directory.Exists(directory) ? Directory.EnumerateFiles(directory, "*.json") : [];
        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            var month = Path.GetFileNameWithoutExtension(file);
            if (throughMonth is not null && string.CompareOrdinal(month, throughMonth) > 0)
            {
                // Draft generation only needs earlier months. Keep any already loaded notice data.
                if (history.Find(h => h.YearMonth == month) is { } cached) loaded.Add(cached);
                continue;
            }
            var read = await store.LoadAsync<ConfirmedRoster>("confirmed/" + Path.GetFileName(file), ct);
            if (read.ReadOnly) { ReadOnly = true; throw new InvalidOperationException(read.Message); }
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
            if (pending.ReadOnly) { ReadOnly = true; throw new InvalidOperationException(pending.Message); }
            recalculationFrom = pending.Value?.FromMonth; RecalculationRequired = recalculationFrom is not null;
            if (RecalculationRequired) await RecalculateFollowingAsync();
            else
            {
                await LoadHistoryAsync(forGeneration ? month : null);
                if (forGeneration && history.Any(h => h.YearMonth == month)) await LoadHistoryAsync();
            }
            var confirmed = history.FirstOrDefault(h => h.YearMonth == month);
            var read = await store.LoadAsync<DraftRoster>(DraftPath(month));
            if (read.ReadOnly) { ReadOnly = true; throw new InvalidOperationException(read.Message); }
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
            YearMonth = month; Confirmed = confirmed; LastEditedCell = null;
            Draft = evaluated?.Draft;
            Evaluation = evaluated?.Evaluation;
            Report = null; Status = null;
            var current = settings.Current;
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
            recoverySettings = current;
            Message = confirmed is not null ? "확정됨 · 보관한 입력과 위반을 표시합니다." : Draft is not null ? "저장한 초안입니다." : "시작 차례를 확인한 뒤 만들어 주세요.";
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
        var issues = SettingsValidator.ValidatePositions(settings.Current, positions);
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
                await store.SaveBatchAsync(new Dictionary<string, object?> { [ConfirmedPath(YearMonth)] = updated });
                Confirmed = updated; Draft = AsDraft(updated);
                var index = history.FindIndex(h => h.YearMonth == YearMonth); if (index >= 0) history[index] = updated;
            }
            else
            {
                var updated = Draft with { Output = options };
                await store.SaveBatchAsync(new Dictionary<string, object?> { [DraftPath(YearMonth)] = updated }); Draft = updated;
            }
            Inform("이 달의 제목·색상·출력 형태를 저장했습니다."); return true;
        }
        catch (Exception ex) when (StorageError(ex)) { RecalculationRequired |= store.HasPendingBatch; Inform("출력 설정을 저장하지 못했습니다. 원본은 유지됩니다. " + ex.Message); return false; }
        finally { Busy = false; Changed?.Invoke(); }
    }
    public async Task<bool> GenerateAsync(bool different = false, StartPositions? thisRun = null)
    {
        if (Busy || ReadOnly || settings.ReadOnly || RecalculationRequired) return false;
        if (settings.Dirty && !await settings.SaveAsync()) { Inform(settings.Message); return false; }
        if (Recovery is null) { if (!await OpenMonthAsync(YearMonth)) return false; }
        if (!PositionsConfirmed && thisRun is null) { Inform("다음 차례와 지난달 빠진 차례 또는 패턴 시작 위치를 확인해 주세요."); return false; }
        var dateLocks=Draft?.Cells.Where(c=>c.IsDateLocked).ToArray()??[];
        var start = new Simple.MonthlyQueueBasis(settings.Current, YearMonth,dateLocks).Resolve(thisRun ?? Positions!,preserveLeaveTurns:true);
        if (thisRun is not null)
        {
            var issues = SettingsValidator.ValidatePositions(settings.Current, start);
            if (issues.Count > 0) { Inform(string.Join("\n", issues.Select(i => i.MessageKo))); return false; }
        }
        if(Draft is { } current&&dateLocks.Length>0)
        {
            var settingsForGeneration=Simple.SimpleSettingsMapper.ForSimpleMode(settings.Current);
            if(!DateLockUnits(dateLocks,current.Snapshot.Settings).SetEquals(DateLockUnits(dateLocks,settingsForGeneration)))
            {
                Inform("같이 근무 짝이 바뀐 확정 칸이 있습니다. 칸의 확정을 해제한 뒤 다시 만들기를 눌러 주세요.");
                return false;
            }
        }
        int lockedSeats=Draft is null?0:SharedSeats.Group(dateLocks,Draft.Snapshot.Settings).Count;
        if(Draft is not null)
        {
            string overwrite=lockedSeats==0?"수동 수정 칸을 포함한 모든 칸을 덮어쓸까요?":
                $"확정한 {lockedSeats}칸을 유지하고 나머지 칸을 다시 배정할까요?";
            if(!Confirm(Confirmed is null?$"기존 초안의 {overwrite}":
                $"월 전체 확정본을 해제합니다. {overwrite} 후속 확정본의 기준도 다시 계산됩니다."))return false;
        }
        var seed = different && Draft is not null ? unchecked(Draft.Snapshot.Seed + 1) : DefaultSeed(YearMonth, settings.Current.SettingsVersion);
        Busy = true; generation = new(); var ct = generation.Token; Report = null; Inform("근무표 생성 중… 취소할 수 있습니다.");
        try
        {
            var input = new GenerateInput(YearMonth, settings.Current, start, Prior(), seed, Budget){DateLocks=dateLocks};
            var result = await Task.Run(() => {var generated=GenerateOperation(input,Solver,ct);if(generated.Draft is { } draft)Simple.RosterGuidance.Prepare(draft);return generated;}, ct);
            ct.ThrowIfCancellationRequested();
            Status = result.Status; Report = result.Report;
            if (result.Draft is null) { Inform(string.Join("\n", result.Issues.Select(i => i.FieldPath + ": " + i.MessageKo))); return false; }
            if(dateLocks.Any(held=>!result.Draft.Cells.Any(c=>c.IsDateLocked&&c.Date==held.Date&&c.TrackId==held.TrackId&&
                c.ShiftTypeId==held.ShiftTypeId&&c.WorkerId==held.WorkerId)))
            {
                Inform("확정한 칸을 유지할 수 없어 이전 근무표를 보존했습니다.");return false;
            }
            var changes = new Dictionary<string, object?> { [DraftPath(YearMonth)] = result.Draft };
            bool replacesConfirmation = Confirmed is not null;
            IReadOnlyList<ConfirmedRoster> following = [];
            if (replacesConfirmation)
            {
                var nextHistory = history.Where(h => h.YearMonth != YearMonth).ToList();
                following = await ComputeFollowingAsync(nextHistory, YearMonth, ct);
                changes[ConfirmedPath(YearMonth)] = null;
                foreach (var updated in following) changes[ConfirmedPath(updated.YearMonth)] = updated;
            }
            // Draft replacement, confirmed deletion and dependent writes commit or roll back together.
            // The same token reaches every Save/Delete and the final commit point.
            await store.SaveBatchAsync(changes, ct);
            Confirmed = null; Draft = result.Draft; Evaluation = result.Evaluation;
            history.RemoveAll(h => h.YearMonth == YearMonth);
            foreach (var updated in following) history[history.FindIndex(h => h.YearMonth == updated.YearMonth)] = updated;
            Inform(Simple.RosterGuidance.Summary(result.Draft!,result.Evaluation?.Violations??[]) + (replacesConfirmation ? FollowingMessage() : ""));
            return true;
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
        LastEditedCell=editedCell;
        if(editedCell is not null)cells.Add(editedCell);
        return await SaveEditedAsync(Draft with { Cells = cells.OrderBy(c => c.Date).ThenBy(c => c.WorkerId, StringComparer.Ordinal).ThenBy(c => c.ShiftTypeId, StringComparer.Ordinal).ToArray() });
    }

    public Task<bool> SetDateLockAsync(RosterCell selected,bool locked)
    {
        if(Busy||ReadOnly||RecalculationRequired||Confirmed is not null||Draft is not { } draft||selected.State!=CellState.Shift)
            return Task.FromResult(false);
        var unit=SharedSeats.Group(draft.Cells.Where(cell=>cell.Date==selected.Date),draft.Snapshot.Settings)
            .FirstOrDefault(cells=>cells.Contains(selected));
        if(unit is null)return Task.FromResult(false);
        var updated=RosterReview.ChangeDateLock(draft,unit,locked,Prior());
        LastEditedCell=updated.Cells.First(cell=>cell.Date==selected.Date&&cell.TrackId==selected.TrackId&&
            cell.ShiftTypeId==selected.ShiftTypeId&&cell.WorkerId==selected.WorkerId);
        return SaveEditedAsync(updated);
    }
    public async Task<bool> ApplyCurrentSettingsAsync()
    {
        if (Busy || ReadOnly || RecalculationRequired || Confirmed is not null || Draft is null) return false;
        if (settings.Dirty && !await settings.SaveAsync()) return false;
        if (!Confirm("칸은 유지하고 현재 설정을 적용해 다시 평가할까요?")) return false;
        return await SaveEditedAsync(Draft, settings.Current, true);
    }
    private async Task<bool> SaveEditedAsync(DraftRoster candidate, Settings? current = null, bool rebase = false)
    {
        Busy = true; Changed?.Invoke();
        var previousDraft = Draft; var previousEvaluation = Evaluation;
        try
        {
            var dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;
            var prior=Prior();
            var reviewed = await Task.Run(async () => {
                var result=RosterReview.Evaluate(candidate,prior,current,rebase);Simple.RosterGuidance.Prepare(result.Draft);
                // Publish the changed cells and warnings before queued layout work. Durable saving
                // still follows below and a storage failure restores the previous draft.
                await dispatcher.InvokeAsync(()=>{
                    Draft=result.Draft;Evaluation=result.Evaluation;Report=null;
                    Inform("수정 결과와 규칙 경고를 표시했습니다. 초안을 저장하는 중입니다…");
                },System.Windows.Threading.DispatcherPriority.Send);
                return result;
            });
            await store.SaveBatchAsync(new Dictionary<string, object?> { [DraftPath(YearMonth)] = reviewed.Draft });
            Inform("수정한 초안을 저장했습니다. 위반이 있어도 확인 후 확정할 수 있습니다."); return true;
        }
        catch (Exception ex) when (StorageError(ex)) { Draft = previousDraft; Evaluation = previousEvaluation; RecalculationRequired |= store.HasPendingBatch; Inform("수정을 저장하지 못했습니다. " + (store.HasPendingBatch ? "저장 복구 재시도가 필요합니다. " : "직전 저장본으로 돌아갔습니다. ") + ex.Message); return false; }
        finally { Busy = false; Changed?.Invoke(); }
    }
    public async Task<bool> ConfirmAsync(CancellationToken ct = default)
    {
        if (Busy || ReadOnly || RecalculationRequired || Draft is null || Confirmed is not null) return false;
        var violations = Evaluation?.Violations ?? [];
        if (!Confirm(Simple.RosterNoticeFormatter.Confirmation(Draft!,violations))) return false;
        Busy = true; Changed?.Invoke();
        try
        {
            var draft=Draft;
            var prior=Prior();
            var d=await Task.Run(()=>RosterReview.RecalculateTurns(draft,prior,ct),ct);
            var value = new ConfirmedRoster(d.YearMonth, d.Cells, d.Snapshot, d.EndPositions, d.Baselines, d.TurnEvents, violations, d.Output);
            var request = await NewRecalculationRequestAsync(ct);
            await store.SaveBatchAsync(new Dictionary<string, object?> { [RecalculationName] = request, [ConfirmedPath(YearMonth)] = value }, ct);
            recalculationFrom = request.FromMonth; RecalculationRequired = true; Draft=d; Confirmed = value;
            history.RemoveAll(h => h.YearMonth == YearMonth); history.Add(value);
            await RecalculateFollowingAsync(ct); Inform("확정했습니다." + FollowingMessage()); return true;
        }
        catch (Exception ex) when (StorageError(ex) || ex is OperationCanceledException) { RecalculationRequired |= store.HasPendingBatch; Inform((RecalculationRequired ? "재계산 필요 · 저장된 상태의 복구 재시도를 눌러 주세요. " : "확정을 저장하지 못했습니다. ") + ex.Message); return false; }
        finally { Busy = false; Changed?.Invoke(); }
    }
    public async Task<bool> UnconfirmAsync(CancellationToken ct = default)
    {
        if (Busy || ReadOnly || RecalculationRequired || Confirmed is null || Draft is null) return false;
        if (!Confirm("확정을 해제하고 초안으로 바꿀까요?" + FollowingMessage() + " 후속 확정본이 있으면 경계·장부 기준과 현재 경고가 바뀔 수 있습니다.")) return false;
        Busy = true; Changed?.Invoke();
        try
        {
            var request = await NewRecalculationRequestAsync(ct);
            await store.SaveBatchAsync(new Dictionary<string, object?> { [RecalculationName] = request, [DraftPath(YearMonth)] = Draft, [ConfirmedPath(YearMonth)] = null }, ct);
            recalculationFrom = request.FromMonth; RecalculationRequired = true; Confirmed = null;
            history.RemoveAll(h => h.YearMonth == YearMonth); await RecalculateFollowingAsync(ct);
            Inform("확정을 해제했습니다." + FollowingMessage()); return true;
        }
        catch (Exception ex) when (StorageError(ex) || ex is OperationCanceledException) { RecalculationRequired |= store.HasPendingBatch; Inform((RecalculationRequired ? "재계산 필요 · 저장된 상태의 복구 재시도를 눌러 주세요. " : "확정 해제를 저장하지 못했습니다. ") + ex.Message); return false; }
        finally { Busy = false; Changed?.Invoke(); }
    }
    private string FollowingMessage() => " 영향 달: " + (history.Any(h => string.CompareOrdinal(h.YearMonth, YearMonth) > 0)
        ? string.Join(", ", history.Where(h => string.CompareOrdinal(h.YearMonth, YearMonth) > 0).Select(h => h.YearMonth).Order(StringComparer.Ordinal)) : "없음");
    public Task<bool> RetryRecalculationAsync() => OpenMonthAsync(requestedMonth ?? YearMonth);
    private async Task<RecalculationRequest> NewRecalculationRequestAsync(CancellationToken ct)
    {
        var pending = await store.LoadAsync<RecalculationRequest>(RecalculationName, ct);
        if (pending.ReadOnly) throw new InvalidOperationException(pending.Message);
        var from = pending.Value is { } old && string.CompareOrdinal(old.FromMonth, YearMonth) < 0 ? old.FromMonth : YearMonth;
        return new(1, from);
    }
    private static async Task<IReadOnlyList<ConfirmedRoster>> ComputeFollowingAsync(IReadOnlyList<ConfirmedRoster> source, string from, CancellationToken ct)
    {
        var working = source.ToList(); var updatedMonths = new List<ConfirmedRoster>();
        foreach (var old in source.Where(h => string.CompareOrdinal(h.YearMonth, from) > 0).OrderBy(h => h.YearMonth, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var reviewed = await Task.Run(() => RosterReview.Evaluate(AsDraft(old), working, rebase: true), ct);
            // Cells, historical input settings and retained violations are deliberately unchanged.
            var updated = old with { Baselines = reviewed.Draft.Baselines, Snapshot = reviewed.Draft.Snapshot };
            working[working.FindIndex(h => h.YearMonth == old.YearMonth)] = updated; updatedMonths.Add(updated);
        }
        ct.ThrowIfCancellationRequested(); return updatedMonths;
    }
    private async Task RecalculateFollowingAsync(CancellationToken ct = default)
    {
        await LoadHistoryAsync(ct: ct);
        foreach (var updated in await ComputeFollowingAsync(history, recalculationFrom ?? YearMonth, ct))
        {
            await store.SaveBatchAsync(new Dictionary<string, object?> { [ConfirmedPath(updated.YearMonth)] = updated }, ct);
            history[history.FindIndex(h => h.YearMonth == updated.YearMonth)] = updated;
        }
        await store.DeleteAsync(RecalculationName, ct);
        recalculationFrom = null; RecalculationRequired = false;
    }
    public static DraftRoster AsDraft(ConfirmedRoster c) => new(c.YearMonth, c.Cells, c.Snapshot, c.EndPositions, c.Baselines, c.TurnEvents, c.Output);
    private static bool StorageError(Exception ex) => ex is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException;
}
