#nullable enable
using System;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Хранит счётчик выстрелов лука Nullweaver (каждый 10-й выстрел — подрывной 100% крит!).
/// </summary>
public sealed class NullweaverPlayer : ModPlayer
{
    private int _shotCount;

    public int ShotCount => _shotCount;
    public bool NextShotIsCritDetonation => _shotCount >= 9;

    public bool ConsumeShotAndCheckCrit(int interval = 10)
    {
        int n = Math.Max(2, interval);
        _shotCount++;
        if (_shotCount >= n)
        {
            _shotCount = 0;
            return true;
        }
        return false;
    }

    public override void UpdateDead() => _shotCount = 0;
    public override void OnEnterWorld() => _shotCount = 0;
}
