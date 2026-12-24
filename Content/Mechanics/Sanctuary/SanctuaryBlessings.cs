using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed class SanctuaryBlessings : ModPlayer
{
    internal const int Duration = 30 * 60 * 60;
    internal static readonly string[] Names = {
        "Живая вода", "Сердце небес", "Ангельская опека",
        "Лёгкость души", "Священная броня", "Благодать"
    };
    internal static readonly Color[] Colors = {
        new(79,255,225), new(255,172,151), new(255,222,127),
        new(134,219,255), new(208,220,246), new(108,255,169)
    };
    private static int Buff(int index) => index switch {
        0 => ModContent.BuffType<SpringWater>(),
        1 => ModContent.BuffType<SkyHeart>(),
        2 => ModContent.BuffType<AngelShelter>(),
        3 => ModContent.BuffType<LightSoul>(),
        4 => ModContent.BuffType<HolyArmor>(),
        5 => ModContent.BuffType<SpringGrace>(),
        _ => 0
    };
    private long _readyAt;
    private int _last = -1, _ticks;
    private bool _met, _metInShadow, _redeemed;
    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    internal long Remaining => Math.Max(0L, _readyAt - Now);
    internal bool Ready => Remaining == 0 && _ticks == 0;
    internal string Status => Remaining > 0
        ? "Следующее благословение через " + Format(Remaining)
        : _ticks > 0 ? "Действует «" + Names[_last] + "»  " + Format((_ticks + 59) / 60)
        : "Благословение доступно";
    private static string Format(long seconds) =>
        $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";

    internal string Greeting()
    {
        var karma = Player.GetModPlayer<RighteousnessPlayer>();
        bool first = !_met;
        _met = true;
        if (karma.IsCorrupted && !_metInShadow)
        {
            _metInShadow = true;
            return "Тяжело было дойти сюда? Дай мне руку. Я верю, что у тебя ещё хватит сил свернуть с этой дороги.";
        }
        if (_metInShadow && !_redeemed && karma.IsRighteous)
        {
            _redeemed = true;
            return "Помнишь, как мы встретились? Я рада, что тогда не отказала тебе.";
        }
        if (!Ready) return "Звезде нужно время. Если хочешь, побудь здесь со мной.";
        if (karma.IsCorrupted) return Main.rand.Next(2) == 0
            ? "Ну что с тобой делать… Подойди поближе." : "Давай сюда ладонь. Вижу, дорога опять была нелёгкой.";
        return first ? "Добро пожаловать к источнику. Отдохни немного. Перед дорогой я могу тебя благословить."
            : "Рада тебя видеть. Снова в путь?";
    }

    internal int Grant()
    {
        if (!Ready || !SanctuaryAccess.Active || Player.dead || !Player.active ||
            Main.netMode != NetmodeID.SinglePlayer) return -1;
        var karma = Player.GetModPlayer<RighteousnessPlayer>();
        int hours = karma.IsCorrupted ? 24 : karma.IsRighteous ? 2 : 4;
        int choice = Main.rand.Next(Names.Length - (_last >= 0 ? 1 : 0));
        if (_last >= 0 && choice >= _last) choice++;
        int type = Buff(choice);
        Player.AddBuff(type, Duration);
        if (!Player.HasBuff(type)) return -1;
        _last = choice;
        _ticks = Duration;
        _readyAt = Now + hours * 3600L;
        return choice;
    }

    // One persistent clock per character. The visible buff is restored after
    // respawn or a subworld transition without granting a fresh duration.
    public override void PostUpdate()
    {
        if (_ticks <= 0 || Player.dead || Player.whoAmI != Main.myPlayer) return;
        int type = Buff(_last);
        if (--_ticks == 0) Player.ClearBuff(type);
        else if (!Player.HasBuff(type)) Player.AddBuff(type, _ticks);
    }

    public override void SaveData(TagCompound tag)
    {
        tag["readyAt"] = _readyAt;
        tag["last"] = _last;
        tag["ticks"] = _ticks;
        tag["met"] = _met;
        tag["shadow"] = _metInShadow;
        tag["redeemed"] = _redeemed;
    }
    public override void LoadData(TagCompound tag)
    {
        _readyAt = tag.GetLong("readyAt");
        _last = tag.ContainsKey("last") ? tag.GetInt("last") : -1;
        if (_last < 0 || _last >= Names.Length) _last = -1;
        _ticks = _last < 0 ? 0 : Math.Clamp(tag.GetInt("ticks"), 0, Duration);
        _met = tag.GetBool("met");
        _metInShadow = tag.GetBool("shadow");
        _redeemed = tag.GetBool("redeemed");
    }

    public override void PostUpdateEquips()
    {
        if (Player.HasBuff(Buff(3)))
            Player.wingTimeMax += (int)(Player.wingTimeMax * .15f);
    }

    public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
    {
        if (healValue > 0 && item.potion && Player.HasBuff(Buff(5)))
            healValue = (int)MathF.Round(healValue * 1.12f);
    }
}

public abstract class SanctuaryGift : ModBuff
{
    public override string Texture => SanctuaryMaterialArt.AssetRoot + "Gifts/" + Name;
    public override void SetStaticDefaults() => Main.buffNoSave[Type] = true;
    public override bool RightClick(int buffIndex) => false;
}
public sealed class SpringWater : SanctuaryGift
{
    public override void Update(Player player, ref int buffIndex) => player.lifeRegen += 4;
}
public sealed class SkyHeart : SanctuaryGift
{
    public override void Update(Player player, ref int buffIndex) => player.statLifeMax2 += player.statLifeMax / 10;
}
public sealed class AngelShelter : SanctuaryGift
{
    public override void Update(Player player, ref int buffIndex) => player.endurance += .05f;
}
public sealed class LightSoul : SanctuaryGift
{
    public override void Update(Player player, ref int buffIndex)
    {
        player.moveSpeed += .1f;
    }
}
public sealed class HolyArmor : SanctuaryGift
{
    public override void Update(Player player, ref int buffIndex) => player.statDefense += 8;
}
public sealed class SpringGrace : SanctuaryGift { }
