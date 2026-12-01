using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
// @trace NUM-001, NUM-002, UI-004
[Serializable]
public sealed class TaskProgressEntry
{
    public string id;
    public int progress;
    public bool claimed;
}

[Serializable]
public sealed class PlayerSaveData
{
    public int version = 2;
    public int stamina = 30;
    public long lastStaminaUtcTicks;
    public int tickets;
    public int coins;
    public bool music = true;
    public bool sfx = true;
    public bool vibration = true;
    /// <summary>最近一次打每日挑战的日期（yyyyMMdd），空表示还没打过。</summary>
    public string dailyChallengeDate = string.Empty;
    public string wheelDay = string.Empty;
    public int wheelSpins;
    public int wheelPrizeKind;
    public int wheelPrizeAmount;
    public long galleryDiscovered;
    public long galleryClaimed;
    public List<TaskProgressEntry> tasks = new List<TaskProgressEntry>();
}

/// <summary>
/// 运行时玩家状态：数值红线全部来自 GameConfig。
/// 存档全部走 PlayerPrefs（普通键值对），不再写 JSON 文件。
/// </summary>
public sealed class PlayerState
{
#if UNITY_EDITOR
    /// <summary>编辑器里每日挑战不限次数；打包后每天一次。</summary>
    public const bool EditorUnlimitedDailyChallenge = true;
#else
    /// <summary>编辑器里每日挑战不限次数；打包后每天一次。</summary>
    public const bool EditorUnlimitedDailyChallenge = false;
#endif

    public event Action Changed;
    public event Action<string> TaskCompleted;

    private readonly GameConfig _config;
    private readonly PlayerSaveData _data;

    // ---------------- PlayerPrefs 键 ----------------
    private const string KeyVersion = "cui_version";
    private const string KeyStamina = "cui_stamina";
    private const string KeyStaminaTicks = "cui_stamina_ticks";
    private const string KeyTickets = "cui_tickets";
    private const string KeyCoins = "cui_coins";
    private const string KeyMusic = "cui_music";
    private const string KeySfx = "cui_sfx";
    private const string KeyVibration = "cui_vibration";
    private const string KeyDailyDate = "cui_daily_date";
    private const string KeyWheelDay = "cui_wheel_day";
    private const string KeyWheelSpins = "cui_wheel_spins";
    private const string KeyWheelPrizeKind = "cui_wheel_prize_kind";
    private const string KeyWheelPrizeAmount = "cui_wheel_prize_amount";
    private const string KeyGalleryDiscovered = "cui_gallery_discovered";
    private const string KeyGalleryClaimed = "cui_gallery_claimed";
    private const string KeyTasks = "cui_tasks";
    private const long GallerySpeciesMask = (1L << GalleryCatalog.SpeciesCount) - 1;

    // 体力恢复使用操作系统提供的 UTC 壁钟，跨场景、退后台和重新启动都保持同一时间基准。
    private static long SystemUtcTicks => DateTime.UtcNow.Ticks;

    public PlayerState(GameConfig config)
    {
        _config = config;
        _data = Load();
        ApplyOfflineStaminaRecovery();
        SettleWheelSpin();
    }

    public int Stamina => _data.stamina;
    public int MaxStamina => _config.maxStamina;
    public int StaminaRecoverySecondsRemaining
    {
        get
        {
            if (_data.stamina >= _config.maxStamina) return 0;

            long now = SystemUtcTicks;
            long recoveryTicks = Math.Max(1L,
                (long)(_config.staminaRecoverSeconds * TimeSpan.TicksPerSecond));
            long lastRecovery = _data.lastStaminaUtcTicks;
            if (lastRecovery <= 0 || lastRecovery > now)
                return (int)Math.Ceiling(recoveryTicks / (double)TimeSpan.TicksPerSecond);

            long elapsed = now - lastRecovery;
            long remaining = recoveryTicks - elapsed % recoveryTicks;
            return (int)Math.Ceiling(remaining / (double)TimeSpan.TicksPerSecond);
        }
    }
    public int Tickets => _data.tickets;
    public int Coins => _data.coins;
    public bool Music => _data.music;
    public bool Sfx => _data.sfx;
    public bool Vibration => _data.vibration;

    public bool CanStartGame => _data.stamina >= _config.startStaminaCost;

    /// <summary>今天还能不能打每日挑战：编辑器里可无限挑战，打包后每天一次、免体力。</summary>
    public bool DailyChallengeAvailable
    {
        get
        {
            return EditorUnlimitedDailyChallenge || _data.dailyChallengeDate != TodayKey;
        }
    }

    /// <summary>最近一次打每日挑战的日期，给界面显示用。</summary>
    public string DailyChallengeDate => _data.dailyChallengeDate;

    /// <summary>记下今天已经打过每日挑战。</summary>
    public void MarkDailyChallengePlayed()
    {
        _data.dailyChallengeDate = TodayKey;
        Notify();
    }

    private static string TodayKey => DateTime.Now.ToString("yyyyMMdd");

    public bool TrySpendStamina(int amount)
    {
        if (amount < 0 || _data.stamina < amount) return false;
        int before = _data.stamina;
        _data.stamina -= amount;
        if (before >= _config.maxStamina && _data.stamina < _config.maxStamina)
            _data.lastStaminaUtcTicks = SystemUtcTicks;
        Notify();
        return true;
    }

    public void AddStamina(int amount)
    {
        if (amount <= 0) return;
        int next = (int)Math.Min(int.MaxValue, (long)_data.stamina + amount);
        if (next == _data.stamina) return;
        _data.stamina = next;
        Notify();
    }

    /// <summary>推进在线自然恢复；返回 true 时 Changed 已触发。</summary>
    public bool UpdateStaminaRecovery()
    {
        if (_data.stamina >= _config.maxStamina) return false;

        long now = SystemUtcTicks;
        long lastRecovery = _data.lastStaminaUtcTicks;
        if (lastRecovery <= 0 || lastRecovery > now)
        {
            _data.lastStaminaUtcTicks = now;
            Save();
            return false;
        }

        long recoveryTicks = Math.Max(1L,
            (long)(_config.staminaRecoverSeconds * TimeSpan.TicksPerSecond));
        long recovered = (now - lastRecovery) / recoveryTicks;
        if (recovered <= 0) return false;

        _data.stamina = (int)Math.Min(_config.maxStamina, _data.stamina + recovered);
        _data.lastStaminaUtcTicks = _data.stamina >= _config.maxStamina
            ? now
            : lastRecovery + recovered * recoveryTicks;
        Notify();
        return true;
    }

    public void AddTickets(int amount)
    {
        if (amount == 0) return;
        long next = Math.Max(0L, Math.Min(int.MaxValue, (long)_data.tickets + amount));
        if (next == _data.tickets) return;
        _data.tickets = (int)next;
        Notify();
    }

    public void AddCoins(int amount)
    {
        if (amount == 0) return;
        long next = Math.Max(0L, Math.Min(int.MaxValue, (long)_data.coins + amount));
        if (next == _data.coins) return;
        _data.coins = (int)next;
        Notify();
    }

    public bool IsGalleryDiscovered(int atlasIndex) => (_data.galleryDiscovered & GalleryBit(atlasIndex)) != 0;

    public bool IsGalleryClaimed(int atlasIndex) => (_data.galleryClaimed & GalleryBit(atlasIndex)) != 0;

    public bool CanClaimGalleryReward(int atlasIndex) => IsGalleryDiscovered(atlasIndex) &&
        !IsGalleryClaimed(atlasIndex) && Coins <= int.MaxValue - GalleryCatalog.CoinReward;

    public void DiscoverGallerySpecies(int atlasIndex)
    {
        long bit = GalleryBit(atlasIndex);
        if (bit == 0 || (_data.galleryDiscovered & bit) != 0) return;

        _data.galleryDiscovered |= bit;
        Notify();
    }

    public int ClaimGalleryReward(int atlasIndex) => ClaimGalleryRewards(GalleryBit(atlasIndex));

    public int ClaimGalleryRewards(IEnumerable<int> atlasIndices)
    {
        if (atlasIndices == null) return 0;

        long requested = 0;
        foreach (int atlasIndex in atlasIndices) requested |= GalleryBit(atlasIndex);
        return ClaimGalleryRewards(requested);
    }

    private int ClaimGalleryRewards(long requested)
    {
        long pending = requested & _data.galleryDiscovered & ~_data.galleryClaimed;
        if (pending == 0) return 0;

        int reward = GalleryCatalog.CoinReward;
        int remainingClaims = (int.MaxValue - Coins) / reward;
        int granted = 0;
        for (int index = 0; index < GalleryCatalog.SpeciesCount && remainingClaims > 0; index++)
        {
            long bit = GalleryBit(index);
            if ((pending & bit) == 0) continue;

            _data.galleryClaimed |= bit;
            granted += reward;
            remainingClaims--;
        }

        if (granted > 0) AddCoins(granted);
        return granted;
    }

    private static long GalleryBit(int atlasIndex) =>
        atlasIndex >= 0 && atlasIndex < GalleryCatalog.SpeciesCount ? 1L << atlasIndex : 0;

    internal int WheelSpinsOn(string day) => _data.wheelDay == day ? _data.wheelSpins : 0;

    internal bool TryStartWheelSpin(string day, bool adCompleted, WheelPrize prize)
    {
        int used = WheelSpinsOn(day);
        bool needsAd = used >= LuckyWheel.CoinSpinsPerDay;
        int cost = needsAd ? 0 : LuckyWheel.CoinCost;
        if (_data.wheelPrizeAmount > 0 || prize.Amount <= 0 || used >= LuckyWheel.DailyLimit
            || needsAd != adCompleted || _data.coins < cost) return false;

        // Persist the spent attempt and the selected prize before the animation starts.
        _data.coins -= cost;
        _data.wheelDay = day;
        _data.wheelSpins = used + 1;
        _data.wheelPrizeKind = (int)prize.Kind;
        _data.wheelPrizeAmount = prize.Amount;
        Notify();
        return true;
    }

    internal int SettleWheelSpin()
    {
        int amount = _data.wheelPrizeAmount;
        if (amount <= 0) return 0;
        var kind = (WheelPrizeKind)_data.wheelPrizeKind;
        int granted = 0;
        switch (kind)
        {
            case WheelPrizeKind.Tickets:
                granted = Math.Min(amount, int.MaxValue - _data.tickets);
                _data.tickets += granted;
                break;
            case WheelPrizeKind.Stamina:
                granted = Math.Min(amount, int.MaxValue - _data.stamina);
                _data.stamina += granted;
                break;
            case WheelPrizeKind.Coins:
                granted = Math.Min(amount, int.MaxValue - _data.coins);
                _data.coins += granted;
                break;
            default:
                Debug.LogError("[PlayerState] Saved wheel reward has an invalid prize type.");
                return 0;
        }
        _data.wheelPrizeKind = 0;
        _data.wheelPrizeAmount = 0;
        Notify();
        return granted;
    }

    public void SetMusic(bool value) { _data.music = value; Notify(); }
    public void SetSfx(bool value) { _data.sfx = value; Notify(); }
    public void SetVibration(bool value) { _data.vibration = value; Notify(); }

    public int GetTaskProgress(string id)
    {
        TaskProgressEntry entry = FindTask(id, false);
        return entry == null ? 0 : entry.progress;
    }

    public bool IsTaskClaimed(string id)
    {
        TaskProgressEntry entry = FindTask(id, false);
        return entry != null && entry.claimed;
    }

    public void ReportTask(string id, int amount)
    {
        TaskProgressEntry entry = FindTask(id, true);
        if (entry == null || entry.claimed || amount <= 0) return;
        entry.progress += amount;
        Notify();
        TaskCompleted?.Invoke(id);
    }

    public void MarkTaskClaimed(string id)
    {
        TaskProgressEntry entry = FindTask(id, true);
        if (entry != null) { entry.claimed = true; Notify(); }
    }

    private TaskProgressEntry FindTask(string id, bool create)
    {
        if (string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < _data.tasks.Count; i++)
            if (_data.tasks[i].id == id) return _data.tasks[i];
        if (!create) return null;
        var entry = new TaskProgressEntry { id = id };
        _data.tasks.Add(entry);
        return entry;
    }

    // @trace NUM-001
    private void ApplyOfflineStaminaRecovery()
    {
        long now = SystemUtcTicks;
        if (_data.lastStaminaUtcTicks <= 0 || _data.lastStaminaUtcTicks > now)
        {
            _data.lastStaminaUtcTicks = now;
            Save();
            return;
        }

        double ticksPerRecovery = Math.Max(1.0, _config.staminaRecoverSeconds * TimeSpan.TicksPerSecond);
        double elapsed = now - _data.lastStaminaUtcTicks;
        long recovered = (long)Math.Floor(elapsed / ticksPerRecovery);
        if (recovered <= 0) return;

        if (_data.stamina >= _config.maxStamina)
        {
            _data.lastStaminaUtcTicks = now;
        }
        else
        {
            int before = _data.stamina;
            _data.stamina = (int)Math.Min(_config.maxStamina, _data.stamina + recovered);
            _data.lastStaminaUtcTicks += (long)(recovered * ticksPerRecovery);
            Debug.Log($"[PlayerState] offline stamina +{_data.stamina - before} -> {_data.stamina}/{_config.maxStamina}");
            if (_data.stamina >= _config.maxStamina) _data.lastStaminaUtcTicks = now;
        }
        Save();
    }

    private void Notify()
    {
        Save();
        Changed?.Invoke();
    }

    // ---------------- PlayerPrefs 读写 ----------------

    private static PlayerSaveData Load()
    {
        var data = new PlayerSaveData();
        // 没有任何存档键时返回默认值（与原来「文件不存在」等价）。
        if (!PlayerPrefs.HasKey(KeyVersion)) return data;

        data.version = PlayerPrefs.GetInt(KeyVersion, data.version);
        data.stamina = Mathf.Max(0, PlayerPrefs.GetInt(KeyStamina, data.stamina));
        data.lastStaminaUtcTicks = long.TryParse(PlayerPrefs.GetString(KeyStaminaTicks, string.Empty), out long ticks)
            ? ticks : 0L;
        data.tickets = PlayerPrefs.GetInt(KeyTickets, data.tickets);
        data.coins = PlayerPrefs.GetInt(KeyCoins, data.coins);
        data.tickets = Math.Max(0, data.tickets);
        data.coins = Math.Max(0, data.coins);
        data.music = PlayerPrefs.GetInt(KeyMusic, data.music ? 1 : 0) != 0;
        data.sfx = PlayerPrefs.GetInt(KeySfx, data.sfx ? 1 : 0) != 0;
        data.vibration = PlayerPrefs.GetInt(KeyVibration, data.vibration ? 1 : 0) != 0;
        data.dailyChallengeDate = PlayerPrefs.GetString(KeyDailyDate, string.Empty);
        data.wheelDay = PlayerPrefs.GetString(KeyWheelDay, string.Empty);
        data.wheelSpins = Mathf.Clamp(PlayerPrefs.GetInt(KeyWheelSpins), 0, LuckyWheel.DailyLimit);
        data.wheelPrizeKind = PlayerPrefs.GetInt(KeyWheelPrizeKind);
        data.wheelPrizeAmount = Mathf.Max(0, PlayerPrefs.GetInt(KeyWheelPrizeAmount));
        data.galleryDiscovered = LoadGalleryMask(KeyGalleryDiscovered, GallerySpeciesMask);
        data.galleryClaimed = LoadGalleryMask(KeyGalleryClaimed, data.galleryDiscovered);
        data.tasks = ParseTasks(PlayerPrefs.GetString(KeyTasks, string.Empty));
        return data;
    }

    private static long LoadGalleryMask(string key, long validMask)
    {
        return long.TryParse(PlayerPrefs.GetString(key, string.Empty), NumberStyles.None,
            CultureInfo.InvariantCulture, out long value) ? value & validMask : 0;
    }

    private void Save()
    {
        PlayerPrefs.SetInt(KeyVersion, _data.version);
        PlayerPrefs.SetInt(KeyStamina, _data.stamina);
        PlayerPrefs.SetString(KeyStaminaTicks, _data.lastStaminaUtcTicks.ToString());
        PlayerPrefs.SetInt(KeyTickets, _data.tickets);
        PlayerPrefs.SetInt(KeyCoins, _data.coins);
        PlayerPrefs.SetInt(KeyMusic, _data.music ? 1 : 0);
        PlayerPrefs.SetInt(KeySfx, _data.sfx ? 1 : 0);
        PlayerPrefs.SetInt(KeyVibration, _data.vibration ? 1 : 0);
        PlayerPrefs.SetString(KeyDailyDate, _data.dailyChallengeDate ?? string.Empty);
        PlayerPrefs.SetString(KeyWheelDay, _data.wheelDay);
        PlayerPrefs.SetInt(KeyWheelSpins, _data.wheelSpins);
        PlayerPrefs.SetInt(KeyWheelPrizeKind, _data.wheelPrizeKind);
        PlayerPrefs.SetInt(KeyWheelPrizeAmount, _data.wheelPrizeAmount);
        PlayerPrefs.SetString(KeyGalleryDiscovered, _data.galleryDiscovered.ToString(CultureInfo.InvariantCulture));
        PlayerPrefs.SetString(KeyGalleryClaimed, _data.galleryClaimed.ToString(CultureInfo.InvariantCulture));
        PlayerPrefs.SetString(KeyTasks, SerializeTasks(_data.tasks));
        PlayerPrefs.Save();
    }

    /// <summary>任务列表格式：id|progress|claimed;id|progress|claimed;...（id 里不含分隔符）。</summary>
    private static string SerializeTasks(List<TaskProgressEntry> tasks)
    {
        var sb = new StringBuilder();
        if (tasks == null) return string.Empty;
        for (int i = 0; i < tasks.Count; i++)
        {
            TaskProgressEntry e = tasks[i];
            if (e == null || string.IsNullOrEmpty(e.id)) continue;
            if (sb.Length > 0) sb.Append(';');
            sb.Append(e.id).Append('|').Append(e.progress).Append('|').Append(e.claimed ? '1' : '0');
        }
        return sb.ToString();
    }

    private static List<TaskProgressEntry> ParseTasks(string raw)
    {
        var list = new List<TaskProgressEntry>();
        if (string.IsNullOrEmpty(raw)) return list;
        string[] chunks = raw.Split(';');
        for (int i = 0; i < chunks.Length; i++)
        {
            if (string.IsNullOrEmpty(chunks[i])) continue;
            string[] parts = chunks[i].Split('|');
            if (parts.Length < 3) continue;
            if (!int.TryParse(parts[1], out int progress)) continue;
            list.Add(new TaskProgressEntry
            {
                id = parts[0],
                progress = progress,
                claimed = parts[2] == "1"
            });
        }
        return list;
    }
}
