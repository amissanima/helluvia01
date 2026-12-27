#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed class SanctuaryBlacksmith : SanctuarySpeaker
{
    private const int FrameSize = 96, Frames = 4;
    private const int FootY = 88, FootX = 43;
    private const float SpriteScale = 1f;
    private const int WalkDistance = 48, StepTicks = 12;
    private const int SwingTicks = 56, InspectTicks = 72;
    private const int RestTicks = 180, AwayTicks = 114, TurnTicks = 24;
    private enum Activity { Rest, Hammer, Examine, TurnOut, GoOut, Wait, TurnBack, Return }
    private enum Pose { Idle, Walk, Forge, Inspect }

    protected override int Station => 13;
    protected override string Sprite => "AzureBlacksmith_Idle";
    internal override string Title => SanctuaryForge.Text("DisplayName");
    internal override string Portrait => Texture;
    internal override Rectangle PortraitFrame => Frame(0);
    private static SanctuaryForge Ledger => Main.LocalPlayer.GetModPlayer<SanctuaryForge>();
    private static Rectangle Frame(int index) => new(0, index * FrameSize, FrameSize, FrameSize);

    private readonly Asset<Texture2D>?[] _sheets = new Asset<Texture2D>?[4];
    private Texture2D Sheet(Pose pose) => (_sheets[(int)pose] ??=
        ModContent.Request<Texture2D>(SanctuaryMaterialArt.AssetRoot + "AzureBlacksmith_" + pose,
            AssetRequestMode.ImmediateLoad)).Value;
    internal override Texture2D PortraitArt => Sheet(Pose.Idle);

    private Offering? _pending;
    private Activity _activity;
    private int _tick, _distance, _strikes;
    private bool _order, _inspect, _takeWalk;
    private int _facing = 1;
    private Pose _pose;
    private int _frame;
    private Vector2 Origin => new(Home.X * 16 + 8, Home.Y * 16);

    internal override bool AtStation =>
        NPC.Bottom.X >= Origin.X - WalkDistance - 1 && NPC.Bottom.X <= Origin.X + 1 &&
        Math.Abs(NPC.Bottom.Y - Origin.Y) < 2;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.npcFrameCount[Type] = Frames;
        NPCID.Sets.NoTownNPCHappiness[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.width = 32;
        NPC.height = 75;
    }

    public override void AI()
    {
        if (!SanctuaryAccess.Active)
        {
            _pending = null;
            NPC.active = false;
            return;
        }

        bool talking = Main.LocalPlayer.talkNPC == NPC.whoAmI;
        if (!talking) _pending = null;

        // Only a real conversation pauses a walk. Proximity never changes the
        // routine or facing. Finish any stroke already in progress.
        if (!talking || _activity is Activity.Hammer or Activity.Examine ||
            (_order && _distance == 0))
            Advance();
        else
            Hold(Pose.Idle, 0);

        NPC.direction = NPC.spriteDirection = _facing;
        NPC.velocity = Vector2.Zero;
        NPC.Bottom = Origin - new Vector2(_distance, 0);
    }

    private void Hold(Pose pose, int frame)
    {
        _pose = pose;
        _frame = frame;
    }

    private void Enter(Activity next)
    {
        _activity = next;
        _tick = 0;
    }

    private void Advance()
    {
        // Queue work instead of restarting a swing or snapping back to the anvil.
        if (_order && _activity is not (Activity.Hammer or Activity.Examine))
        {
            if (_distance == 0)
            {
                _order = false;
                _strikes = 1;
                _takeWalk = false;
                Enter(Activity.Hammer);
            }
            else if (_activity is Activity.GoOut or Activity.Wait)
                Enter(Activity.TurnBack);
        }

        int t = _tick++;
        Hold(Pose.Idle, 0);
        switch (_activity)
        {
            case Activity.Rest:
                _facing = 1;
                if (_tick >= RestTicks)
                {
                    if (_takeWalk) Enter(Activity.TurnOut);
                    else
                    {
                        _strikes = 2;
                        _takeWalk = true;
                        Enter(Activity.Hammer);
                    }
                }
                break;
            case Activity.Hammer:
                _facing = 1;
                // Lift slowly, strike, then settle before the next swing.
                Hold(Pose.Forge, t < 10 ? 0 : t < 21 ? 1 : t < 32 ? 2 : t < 46 ? 3 : 0);
                if (_tick >= SwingTicks)
                {
                    if (--_strikes > 0) Enter(Activity.Hammer);
                    else if (_inspect && !_order)
                    {
                        _inspect = false;
                        Enter(Activity.Examine);
                    }
                    else Enter(Activity.Rest);
                }
                break;
            case Activity.Examine:
                Hold(Pose.Inspect, t * Frames / InspectTicks);
                if (_tick >= InspectTicks) Enter(Activity.Rest);
                break;
            case Activity.TurnOut:
                _facing = -1;
                if (_tick >= TurnTicks) Enter(Activity.GoOut);
                break;
            case Activity.GoOut:
                _facing = -1;
                Walk(++_distance);
                if (_distance == WalkDistance) Enter(Activity.Wait);
                break;
            case Activity.Wait:
                if (_tick >= AwayTicks) Enter(Activity.TurnBack);
                break;
            case Activity.TurnBack:
                _facing = 1;
                if (_tick >= TurnTicks) Enter(Activity.Return);
                break;
            case Activity.Return:
                _facing = 1;
                --_distance;
                Walk(WalkDistance - _distance);
                if (_distance == 0)
                {
                    _takeWalk = false;
                    Enter(Activity.Rest);
                }
                break;
        }
    }

    private void Walk(int pixels)
    {
        // Pose changes follow distance travelled, never the global frame clock.
        int phase = ((pixels + StepTicks / 2) / StepTicks) % Frames;
        Hold(Pose.Walk, (phase + 1) % Frames);
    }

    public override void FindFrame(int frameHeight)
    {
        NPC.frame.Y = _frame * frameHeight;
        NPC.frame.Height = frameHeight;
    }

    internal override void DrawResident(SpriteBatch batch, Vector2 screenPos, Color color)
    {
        Texture2D sheet = Sheet(_pose);
        Rectangle source = Frame(_frame);
        Vector2 position = NPC.Bottom - screenPos + new Vector2(4, 0);
        // The feet of the idle/walk sheets are four pixels right of the
        // working poses. Keep the same world pivot through turns and strikes.
        bool flip = _facing < 0;
        int pivot = _pose is Pose.Idle or Pose.Walk ? FootX + 4 : FootX;
        Vector2 anchor = new(flip ? FrameSize - pivot : pivot, FootY);
        batch.Draw(sheet, position, source, Color.Lerp(color, Color.White, .42f), 0f,
            anchor, SpriteScale, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    public override string GetChat()
    {
        _pending = null;
        if (SanctuaryForgeRewards.Eligible(Main.LocalPlayer, out bool locked).Count == 0)
            return SanctuaryForge.Text(locked ? "Locked" : "Exhausted");
        if (Ledger.Progress > 0) return SanctuaryForge.Text("Continue");
        return SanctuaryForge.Text("Chat.Line" + (Main.rand.Next(3) + 1));
    }

    internal override DialogueAction Action
    {
        get
        {
            bool confirm = _pending.HasValue;
            bool available = SanctuaryForgeRewards.Eligible(Main.LocalPlayer, out bool locked).Count > 0;
            bool valid = Offering.Inspect(Main.LocalPlayer, out var item);
            string detail = !available ? SanctuaryForge.Text(locked ? "LockedShort" : "ExhaustedShort")
                : Main.LocalPlayer.HeldItem.favorited ? SanctuaryForge.Text("Favorite")
                : valid ? SanctuaryForge.Text("Tier", item.Tier, item.Points) : SanctuaryForge.Text("HoldItem");
            return new(SanctuaryForge.Text(confirm ? "ConfirmButton" : "OfferButton"),
                SanctuaryForge.Text("Status", Ledger.Progress, SanctuaryForge.Goal, detail),
                Ledger.CanInteract(this) && (confirm || (valid && available)),
                Ledger.Progress, SanctuaryForge.Goal, valid && available ? item.Points : 0);
        }
    }

    internal override void Accept()
    {
        if (!Ledger.CanInteract(this)) return;
        if (_pending is Offering quote)
        {
            _pending = null;
            bool ok = Ledger.Submit(this, quote, out string response, out bool rewarded);
            Say(response);
            if (!ok) return;
            _order = true;
            _inspect |= rewarded;
            SoundEngine.PlaySound(rewarded ? SoundID.Item4 : SoundID.Tink, NPC.Center);
            return;
        }
        if (SanctuaryForgeRewards.Eligible(Main.LocalPlayer, out bool locked).Count == 0)
        {
            Say(SanctuaryForge.Text(locked ? "Locked" : "Exhausted"));
            return;
        }
        if (!Offering.Inspect(Main.LocalPlayer, out var item))
        {
            Say(SanctuaryForge.Text("Invalid"));
            return;
        }
        _pending = item;
        int next = Ledger.Progress + item.Points;
        string result = next >= SanctuaryForge.Goal ? SanctuaryForge.Text("ReadyReward")
            : SanctuaryForge.Text("NextProgress", next, SanctuaryForge.Goal);
        Say(SanctuaryForge.Text("Confirm", item.Source.AffixName(), result));
    }
}
