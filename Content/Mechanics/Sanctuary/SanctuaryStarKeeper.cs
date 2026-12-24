using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed partial class SanctuaryStarKeeper : SanctuarySpeaker
{
    private const int Range = 32;
    // The front lip of the basin starts four pixels below the tile plane.
    private const int BankOffset = 7;
    private const float SpriteScale = 1.24f;
    // Seven planted frames per half-step, one source pixel per frame.
    private const float Speed = SpriteScale / WalkTicks;
    private const int WaitTicks = 180;
    protected override int Station => 12;
    protected override string Sprite => "KeeperV3";
    private Vector2 Origin => new(Home.X * 16 + 8, Home.Y * 16 + BankOffset);
    internal override bool AtStation => Math.Abs(NPC.Bottom.X - Origin.X) <= Range + 1
        && Math.Abs(NPC.Bottom.Y - Origin.Y) < 2;

    private int _wait = WaitTicks, _heading = 1, _cast, _talk;
    private float _offset;
    private bool _walking;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.npcFrameCount[Type] = FrameCount;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.width = 30;
        NPC.height = 62;
    }

    public override void AI()
    {
        if (!SanctuaryAccess.Active)
        {
            NPC.active = false;
            return;
        }

        // SanctuaryRuntime creates residents only in single player.
        Player player = Main.LocalPlayer;
        bool talking = player.talkNPC == NPC.whoAmI;
        bool nearby = player.active && !player.dead &&
            Vector2.DistanceSquared(player.Center, NPC.Center) < 96f * 96f;
        _talk = talking ? Math.Min(_talk + 1, 120) : 0;
        if (_cast > 0 && --_cast == 2 * CastTicks)
        {
            CombatText.NewText(player.Hitbox, SanctuaryBlessings.Colors[_gift], SanctuaryBlessings.Names[_gift]);
            Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.Item4, NPC.Center);
        }
        _walking = false;
        int facing = NPC.direction;
        if (talking || nearby || _cast > 0)
        {
            _wait = 60;
            float dx = player.Center.X - NPC.Center.X;
            if (Math.Abs(dx) > 4 && _cast == 0) facing = Math.Sign(dx);
        }
        else if (_wait > 0) _wait--;
        else
        {
            facing = _heading;
            _walking = true;
            _offset = Math.Clamp(_offset + Speed * _heading, -Range, Range);
            if (Math.Abs(_offset) >= Range)
            {
                _heading = -_heading;
                _wait = WaitTicks;
            }
        }
        NPC.direction = NPC.spriteDirection = facing == -1 ? -1 : 1;
        NPC.velocity = Vector2.Zero;
        NPC.Bottom = Origin + new Vector2(_offset, 0);
    }

    private int _gift;
    internal const string Offer = "Получить благословение";
    private static SanctuaryBlessings Gifts => Main.LocalPlayer.GetModPlayer<SanctuaryBlessings>();

    public override string GetChat() => Gifts.Greeting();

    internal override string Title => "Хранительница звезды";
    internal override string Portrait => Texture + "_Idle";
    internal override Rectangle PortraitFrame =>
        new(5, (int)(Main.GameUpdateCount / 5 % 24) * 84 + 31, 46, 53);
    internal override DialogueAction Action => new(Offer, Gifts.Status, Gifts.Ready);

    internal override void Accept()
    {
        if (_cast > 0 || !NPC.active || Main.LocalPlayer.talkNPC != NPC.whoAmI) return;
        int choice = Gifts.Grant();
        if (choice < 0)
        {
            Say(Gifts.Ready ? "Освободи место для благословения и подойди ещё раз." : Gifts.Status);
            return;
        }
        _gift = choice;
        _cast = CastDuration;
        // Closing the chat also lets the animation play with autopause enabled.
        SanctuaryDialogue.Close();
    }
}
