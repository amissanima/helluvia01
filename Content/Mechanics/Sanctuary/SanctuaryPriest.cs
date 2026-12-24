#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed class SanctuaryPriest : SanctuarySpeaker
{
    protected override int Station => 6;
    protected override string Sprite => "AzurePriest_Idle";
    internal override string Title => "Священник лазурного алтаря";
    internal override string Portrait => Texture;
    internal override Rectangle PortraitFrame => Frame((int)(Main.GameUpdateCount / 9 % 12));
    private const float SpriteScale = 1.1f * 1.15f;
    private static Rectangle Frame(int index) => new(0, index * 64, 48, 64);
    private static SanctuaryOfferings Altar => Main.LocalPlayer.GetModPlayer<SanctuaryOfferings>();
    private Offering? _pending;
    private int _ritual;
    private bool _rewarded;
    internal override Texture2D PortraitArt => ModContent.GetInstance<SanctuaryPriestArt>().Sheet(Portrait);

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.npcFrameCount[Type] = 12;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.width = 37;
        NPC.height = 69;
    }

    public override void AI()
    {
        base.AI();
        if (Main.LocalPlayer.talkNPC != NPC.whoAmI) _pending = null;
        if (_ritual > 0) _ritual--;
    }

    internal override void DrawResident(SpriteBatch batch, Vector2 screenPos, Color color)
    {
        int row = (int)(Main.GameUpdateCount / 9 % 12);
        var sheet = PortraitArt;
        if (_ritual > 0)
        {
            row = (72 - _ritual) / 6;
            var root = SanctuaryMaterialArt.AssetRoot + "AzurePriest_";
            sheet = ModContent.GetInstance<SanctuaryPriestArt>().Sheet(root + (_rewarded ? "Blessing" : "Prayer"));
        }
        batch.Draw(sheet, NPC.Bottom - screenPos, Frame(row), Color.Lerp(color, Color.White, .42f),
            0, new Vector2(24,62), SpriteScale,
            NPC.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    public override string GetChat()
    {
        _pending = null;
        if (Alignment.IsCorrupted && Main.rand.Next(2) == 0)
            return "Я не стану спрашивать, зачем тебе понадобилась такая сила. У каждого свои причины.";
        if (Altar.Progress > 0)
            return "Алтарь помнит каждое подношение. Принесёшь ещё что-нибудь?";
        if (Alignment.IsCorrupted)
            return "Здесь судят о том, что ты готов отпустить. Возьми в руки осквернённую вещь, и я приму её.";
        return Main.rand.Next(5) switch
        {
            0 => "Возьми в руки осквернённую вещь. Я приму её у алтаря. Когда чаша наполнится, ты получишь ангельский дар.",
            1 => "Порой труднее всего расстаться с тем, что не раз спасало тебе жизнь. Если решишься, я здесь.",
            2 => "Не спеши. У алтаря время течёт не так быстро, как тебе кажется.",
            3 => "Раньше я тоже носил оружие. Теперь предпочитаю вещи, которые не пытаются меня убить.",
            _ => "Хранительница опять забыла отдохнуть. Если будешь у водопада, напомни ей."
        };
    }

    internal override DialogueAction Action
    {
        get
        {
            int points = Altar.Progress;
            bool valid = Offering.Inspect(Main.LocalPlayer, out var item);
            bool confirm = _pending.HasValue;
            string detail = valid ? $"Скверна {item.Tier} · +{item.Points}" : "Возьми вещь со скверной в руки";
            if (Main.LocalPlayer.HeldItem.favorited) detail = "Сначала сними отметку избранного";
            return new(confirm ? "Подтвердить подношение" : "Сделать подношение",
                $"{points} / {SanctuaryOfferings.Goal}   ·   {detail}", valid || confirm,
                points, SanctuaryOfferings.Goal, valid ? item.Points : 0);
        }
    }

    internal override void Accept()
    {
        if (_pending is Offering quote)
        {
            _pending = null;
            bool ok = Altar.Submit(this, quote, out string reply, out bool granted);
            Say(reply);
            if (!ok) return;
            _rewarded = granted;
            _ritual = 72;
            SoundEngine.PlaySound(granted ? SoundID.Item4 : SoundID.Item29, NPC.Center);
            return;
        }
        if (!Offering.Inspect(Main.LocalPlayer, out var item))
        {
            Say("Я принимаю только осквернённые вещи. Избранные предметы останутся при тебе.");
            return;
        }
        _pending = item;
        Say($"Отдать «{item.Source.AffixName()}» ×1? Вещь исчезнет навсегда. Надеюсь, ты не пожалеешь о своём решении. " +
            (Altar.Progress + item.Points >= SanctuaryOfferings.Goal
                ? "Алтарь наполнится и дарует случайный ангельский дар."
                : $"Шкала после подношения — {Altar.Progress + item.Points} / {SanctuaryOfferings.Goal}."));
    }
}
