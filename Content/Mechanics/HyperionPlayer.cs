#nullable enable
using System;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Счётчик выстрелов лука Hyperion: каждая 3-я стрела становится сверхзвуковым пробивным Тахионным Копьём!
/// </summary>
public sealed class HyperionPlayer : ModPlayer
{
    private int _shotCounter;

    public int ShotCounter => _shotCounter;

    public bool ConsumeShotAndIsTachyon(int everyN)
    {
        int n = Math.Max(2, everyN);
        _shotCounter++;
        if (_shotCounter >= n)
        {
            _shotCounter = 0;
            return true;
        }
        return false;
    }

    public override void UpdateDead() => _shotCounter = 0;
    public override void OnEnterWorld() => _shotCounter = 0;
}
