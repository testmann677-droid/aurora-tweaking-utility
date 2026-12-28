using System.IO;
using AuroraTweaks.Core.Abstractions;
using AuroraTweaks.Core.Engine;
using AuroraTweaks.Core.Insights;
using AuroraTweaks.Core.Models;
using AuroraTweakingUtility.Data;
using AuroraTweakingUtility.Models;

namespace AuroraTweakingUtility.Services;

public sealed record BulkOutcome(int Applied, int AlreadyOn, int Skipped, int Failed, IReadOnlyList<string> Errors, string? Note);

/// <summary>
/// The single owner of the real tweak engine. It applies and reverts tweaks, records their
/// state on the cards, and runs bundles one tweak at a time.
/// </summary>
public sealed class TweakService
{
    private readonly TweakRuntime _runtime;
    private readonly TweakEngine _engine;
    private readonly Dictionary<string, IOptimization> _tweaks;
    private readonly Dictionary<string, TweakCard> _cards = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly HashSet<string> _freeChosen = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _freeChosenPath;

    public TweakService()
    {
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AuroraTweakingUtility");
        _freeChosenPath = Path.Combine(root, "free-chosen.txt");
        _runtime = new TweakRuntime(new AppPaths(root));
        TweakRuntime.Current = _runtime;
        _tweaks = TweakDiscovery.DiscoverAll().ToDictionary(t => t.Key, StringComparer.OrdinalIgnoreCase);
        _engine = new TweakEngine(_runtime, _tweaks.Values);
    }

    public TweakRuntime Runtime => _runtime;
    public IReadOnlyDictionary<string, IOptimization> Tweaks => _tweaks;
    public bool StatesLoaded { get; private set; }

    public event Action? StateChanged;

    public int AppliedCount => _cards.Values.Count(c => c.IsOn);
    public int TotalCount => _cards.Count;
    public int Limit => AppEdition.TweakLimit;
    public bool FreeLimitReached => AppEdition.IsFree && _freeChosen.Count >= AppEdition.TweakLimit;
    public bool BasicLimitReached => AppEdition.IsBasic && AppliedCount >= AppEdition.TweakLimit;
    public bool AtLimit => FreeLimitReached || BasicLimitReached;

    private void LoadFreeChosen()
    {
        _freeChosen.Clear();
        try
        {
            if (File.Exists(_freeChosenPath))
            {
                foreach (var line in File.ReadAllLines(_freeChosenPath))
                {
                    if (!string.IsNullOrWhiteSpace(line) && _freeChosen.Count < 10)
                    {
                        _freeChosen.Add(line.Trim());
                    }
                }
            }
        }
        catch
        {
            // A broken file must not stop the app.
        }
    }

    private void SaveFreeChosen()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_freeChosenPath)!);
            File.WriteAllLines(_freeChosenPath, _freeChosen.OrderBy(k => k, StringComparer.OrdinalIgnoreCase));
        }
        catch
        {
            // Best effort; the choice still holds for this session.
        }
    }

    /// <summary>Applies the edition lock look: locked cards stay visible but blurred and not clickable.</summary>
    public void RefreshLocks()
    {
        foreach (var card in _cards.Values)
        {
            bool locked;
            if (AppEdition.IsFree)
            {
                locked = !card.IsOn && _freeChosen.Count >= AppEdition.TweakLimit && !_freeChosen.Contains(card.Key);
            }
            else if (AppEdition.IsBasic)
            {
                locked = !card.IsOn && AppliedCount >= AppEdition.TweakLimit;
            }
            else
            {
                locked = false;
            }

            card.IsLocked = locked;
            card.LockReason = AuroraShared.Loc.T("lock.locked", "Locked");
        }
    }

    public void RegisterCards(IEnumerable<TweakCard> cards)
    {
        _cards.Clear();
        foreach (var card in cards)
        {
            _cards[card.Key] = card;
        }
    }

    public TweakCard? FindCard(string key) => _cards.TryGetValue(key, out var card) ? card : null;

    public IReadOnlyList<TweakCard> CardsForKeys(IEnumerable<string> keys)
    {
        var list = new List<TweakCard>();
        foreach (var key in keys)
        {
            if (_cards.TryGetValue(key, out var card) && !list.Contains(card))
            {
                list.Add(card);
            }
        }
        return list;
    }

    /// <summary>Loads on/off state from the revert records. Fast: one folder read, no shell calls.</summary>
    public async Task LoadStatesAsync()
    {
        HashSet<string> ids;
        try
        {
            var records = await Task.Run(async () => await _runtime.Reverts.GetAllAsync()).ConfigureAwait(true);
            ids = records.Select(r => r.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        foreach (var card in _cards.Values)
        {
            var on = RecordIdsFor(card).Any(ids.Contains);
            card.IsOn = on;
            card.StatusText = on ? "Applied" : "Not applied";
        }

        if (AppEdition.IsFree)
        {
            LoadFreeChosen();
            foreach (var onCard in _cards.Values.Where(c => c.IsOn))
            {
                if (_freeChosen.Count >= AppEdition.TweakLimit)
                {
                    break;
                }
                _freeChosen.Add(onCard.Key);
            }
            SaveFreeChosen();
        }

        RefreshLocks();
        StatesLoaded = true;
        StateChanged?.Invoke();
    }

    public async Task<ApplyResult> SetAsync(TweakCard card, bool on, int? presetIndex = null)
    {
        await _gate.WaitAsync().ConfigureAwait(true);
        try
        {
            if (on && !card.IsOn)
            {
                if (AppEdition.IsFree && !_freeChosen.Contains(card.Key) && _freeChosen.Count >= AppEdition.TweakLimit)
                {
                    return ApplyResult.Fail(AuroraShared.Loc.T("edition.freeLimit", "Free tweak limit reached. Your 10 chosen tweaks are yours for good."));
                }
                if (AppEdition.IsBasic && AppliedCount >= AppEdition.TweakLimit)
                {
                    return ApplyResult.Fail(AuroraShared.Loc.T("edition.basicLimit", "Basic limit reached. Revert a tweak before you apply another."));
                }
            }

            ApplyResult result;
            if (card.IsPowerPlanGroup)
            {
                result = await SetPowerPlanAsync(card, on, presetIndex ?? card.SelectedPresetIndex).ConfigureAwait(true);
            }
            else if (!_tweaks.TryGetValue(card.Key, out var tweak))
            {
                result = ApplyResult.Fail($"{card.Title} is not in this build.");
            }
            else
            {
                result = on
                    ? await _engine.ApplyAsync(tweak, confirmRisky: true).ConfigureAwait(true)
                    : await _engine.RevertAsync(tweak).ConfigureAwait(true);
            }

            await SyncCardAsync(card).ConfigureAwait(true);
            if (on && result.Success && AppEdition.IsFree && _freeChosen.Count < AppEdition.TweakLimit)
            {
                _freeChosen.Add(card.Key);
                SaveFreeChosen();
            }
            RefreshLocks();
            StateChanged?.Invoke();
            return result;
        }
        catch (Exception ex)
        {
            try
            {
                await SyncCardAsync(card).ConfigureAwait(true);
            }
            catch
            {
                // Keep the original error.
            }
            StateChanged?.Invoke();
            return ApplyResult.Fail(Short(ex.Message));
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Applies every card in the list that is not already on. Confirmation is the caller's job.</summary>
    public async Task<BulkOutcome> ApplyManyAsync(IReadOnlyList<TweakCard> cards, IProgress<string>? progress = null)
    {
        var applied = 0;
        var already = 0;
        var skipped = 0;
        var failed = 0;
        var errors = new List<string>();
        string? note = null;
        var index = 0;

        foreach (var card in cards)
        {
            index++;
            if (card.IsOn)
            {
                already++;
                progress?.Report($"Already on: {card.Title} ({index}/{cards.Count})");
                continue;
            }

            if (card.IsPowerPlanGroup)
            {
                already++;
                continue;
            }

            if (AppEdition.IsBasic && AppliedCount >= AppEdition.TweakLimit)
            {
                skipped++;
                errors.Add(AuroraShared.Loc.T("edition.basicLimit", "Basic limit reached. Revert a tweak before you apply another."));
                break;
            }

            progress?.Report($"Applying {card.Title} ({index}/{cards.Count})");
            await _gate.WaitAsync().ConfigureAwait(true);
            try
            {
                if (!_tweaks.TryGetValue(card.Key, out var tweak))
                {
                    failed++;
                    errors.Add($"{card.Title}: not in this build");
                    continue;
                }

                var result = await _engine.ApplyAsync(tweak, confirmRisky: true).ConfigureAwait(true);
                if (result.Success)
                {
                    applied++;
                    if (result.Message.Contains("restore point limit", StringComparison.OrdinalIgnoreCase))
                    {
                        note = RestorePointService.DailyLimitMessage;
                    }
                    else if (result.Message.Contains("registry backup created instead", StringComparison.OrdinalIgnoreCase))
                    {
                        var noteIndex = result.Message.IndexOf("Restore point failed", StringComparison.OrdinalIgnoreCase);
                        note = noteIndex >= 0 ? result.Message[noteIndex..].Trim() : result.Message;
                    }
                }
                else if (result.Skipped)
                {
                    skipped++;
                    card.IsSupported = false;
                    card.ConditionNote = result.Message;
                    errors.Add($"{card.Title}: {result.Message}");
                }
                else
                {
                    failed++;
                    errors.Add($"{card.Title}: {Short(result.Message)}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                errors.Add($"{card.Title}: {Short(ex.Message)}");
            }
            finally
            {
                await SyncCardAsync(card).ConfigureAwait(true);
                _gate.Release();
            }
        }

        RefreshLocks();
        StateChanged?.Invoke();
        return new BulkOutcome(applied, already, skipped, failed, errors, note);
    }

    public async Task<RestorePointResult> CreateRestorePointAsync()
    {
        try
        {
            return await Task.Run(async () => await _runtime.RestorePoints.CreateRestorePointNowAsync()).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            return new RestorePointResult(false, false, Short(ex.Message));
        }
    }

    public async Task<int> GetBackupCountAsync()
    {
        try
        {
            var list = await Task.Run(async () => await _runtime.Backups.ListAsync()).ConfigureAwait(true);
            return list.Count;
        }
        catch
        {
            return 0;
        }
    }

    private async Task<ApplyResult> SetPowerPlanAsync(TweakCard card, bool on, int presetIndex)
    {
        var revertedAny = false;
        foreach (var key in CatalogLayout.PowerPlanPresets)
        {
            if (!_tweaks.TryGetValue(key, out var existing))
            {
                continue;
            }
            if (!await _runtime.Reverts.ExistsAsync(existing.Id).ConfigureAwait(true))
            {
                continue;
            }

            var revert = await _engine.RevertAsync(existing).ConfigureAwait(true);
            if (!revert.Success)
            {
                return revert;
            }
            revertedAny = true;
        }

        if (!on)
        {
            return revertedAny
                ? ApplyResult.Ok("Previous power plan restored.")
                : ApplyResult.Fail("No power plan preset is active.");
        }

        presetIndex = Math.Clamp(presetIndex, 0, CatalogLayout.PowerPlanPresets.Count - 1);
        var chosenKey = CatalogLayout.PowerPlanPresets[presetIndex];
        if (!_tweaks.TryGetValue(chosenKey, out var tweak))
        {
            return ApplyResult.Fail("That power plan preset is not in this build.");
        }

        var result = await _engine.ApplyAsync(tweak, confirmRisky: true).ConfigureAwait(true);
        if (!result.Success)
        {
            return result;
        }

        return presetIndex == 0
            ? ApplyResult.Ok("Aurora Performance Plan is now the active power plan.")
            : ApplyResult.Ok($"{card.Presets[presetIndex].Label} is now the active power plan.");
    }

    private async Task SyncCardAsync(TweakCard card)
    {
        var applied = false;
        if (card.IsPowerPlanGroup)
        {
            for (var i = 0; i < CatalogLayout.PowerPlanPresets.Count; i++)
            {
                if (!_tweaks.TryGetValue(CatalogLayout.PowerPlanPresets[i], out var tweak))
                {
                    continue;
                }
                if (await _runtime.Reverts.ExistsAsync(tweak.Id).ConfigureAwait(true))
                {
                    applied = true;
                    card.SelectedPresetIndex = i;
                    break;
                }
            }
        }
        else
        {
            applied = await _runtime.Reverts.ExistsAsync(card.Id).ConfigureAwait(true);
        }

        card.IsOn = applied;
        card.StatusText = applied ? "Applied" : "Not applied";
    }

    private IReadOnlyList<string> RecordIdsFor(TweakCard card)
    {
        if (!card.IsPowerPlanGroup)
        {
            return [card.Id];
        }

        var ids = new List<string>();
        foreach (var key in CatalogLayout.PowerPlanPresets)
        {
            if (_tweaks.TryGetValue(key, out var tweak))
            {
                ids.Add(tweak.Id);
            }
        }
        return ids;
    }

    private static string Short(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "unknown error";
        }
        var line = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? text;
        return line.Length > 180 ? line[..180] + "…" : line.Trim();
    }
}
