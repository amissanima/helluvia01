using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Familiar;

public sealed class FamiliarPet : BaseCompanionPet
{
    internal FamiliarSkin Skin {get;private set;}=FamiliarSkins.Munchkin;
    public override PetProfile Profile=>Skin.Profile;
    public override void SetStaticDefaults(){base.SetStaticDefaults();if(!Main.dedServ)FamiliarSkins.Validate(Mod.Name);}
    public override int BuffType=>ModContent.BuffType<FamiliarBuff>();
    private PetStateMachine state;
    private readonly FamiliarBrain brain=new();
    private readonly FamiliarMovement movement=new();
    private readonly Queue<ulong> clicks=new();
    private int memeCooldown;
    private readonly FamiliarDialogue dialogue=new();
    private int attentionCooldown, lowHealthCooldown, rainCooldown;
    private bool wasWorried, wasRaining;
    internal byte SpeechVariant {get;private set;}
    internal byte LightStrength {get;private set;}=100;
    internal int PetTicks {get;private set;}
    internal int MemeTicks {get;private set;}
    internal int JoyTicks {get;private set;}
    internal int AlertTicks {get;private set;}
    internal FamiliarSpeech Speech {get;private set;}
    internal int SpeechTicks {get;private set;}
    internal FamiliarTask Task {get;private set;}
    internal int CarryType {get;private set;}
    internal FamiliarBrain Brain=>brain;
    internal int StretchTicks=>movement.StretchTicks;
    internal bool Hovered=>new Rectangle((int)Projectile.Bottom.X-28,(int)Projectile.Bottom.Y-40,56,44).Contains(Main.MouseWorld.ToPoint());
    public override void SetDefaults()
    {
        base.SetDefaults();Projectile.friendly=false;Projectile.hostile=false;Projectile.ignoreWater=true;
    }
    public override void AI()
    {
        var p=Projectile;Player owner=Main.player[p.owner];
        if(!owner.active||owner.dead||!owner.HasBuff(BuffType))
        {if(p.owner==Main.myPlayer||!owner.active)p.Kill();return;}
        p.timeLeft=2;state??=new PetStateMachine(p);state.Tick();
        var data=owner.GetModPlayer<FamiliarPlayer>();data.PetIndex=p.whoAmI;
        if(PetTicks>0)PetTicks--;
        if(MemeTicks>0)
        {
            if(--MemeTicks==0 && Speech==FamiliarSpeech.Meme)SpeechTicks=0;
        }
        else if(memeCooldown>0)memeCooldown--;
        if(JoyTicks>0)JoyTicks--;if(AlertTicks>0)AlertTicks--;
        if(SpeechTicks>0)SpeechTicks--;
        if(p.owner==Main.myPlayer)
        {
            var selected=FamiliarSkins.Resolve(data.SkinId);
            if(Skin!=selected && MemeTicks==0){Skin=selected;p.netUpdate=true;}
            // Keep the existing pet hotkey usable as an alternative to the mouse.
            if(owner.GetModPlayer<CompanionPlayer>().ConsumeScratch() && (Hovered || owner.Distance(p.Center)<FamiliarSettings.InteractionRange))PetClick();
            // Stop the gag when recalled from a distance, disabled or unsafe. The audio callback stops too.
            if(MemeTicks>0 && (!data.MemeEnabled || brain.BossActive || data.Bosses.Active || p.Distance(owner.Center)>Profile.Follow.FlightDistance || p.lavaWet))
            {MemeTicks=0;if(Speech==FamiliarSpeech.Meme)SpeechTicks=0;p.netUpdate=true;}
            bool spinInPlace=MemeTicks>0 && !p.wet && PetContext.Supported(p);
            if(spinInPlace)
            {
                // Pause job execution, not just the drawing; no hidden deposits while spinning.
                p.tileCollide=true;p.velocity=new Vector2(0,Profile.Hop.Gravity);
                state.Enter(FamiliarPose.Sit);
            }
            else
            {
                data.Habits.Tick(this,data);
                brain.Step(this,data);
                if(Task!=brain.Task || CarryType!=brain.CarryType){Task=brain.Task;CarryType=brain.CarryType;p.netUpdate=true;}
                movement.Step(this,owner,state,brain);
            }
            if(LightStrength!=data.LanternBrightness){LightStrength=(byte)data.LanternBrightness;p.netUpdate=true;}
            if((data.Quiet || data.TalkFrequency==0) && Speech!=FamiliarSpeech.Meme)SpeechTicks=0;
            if(attentionCooldown>0)attentionCooldown--;
            if(lowHealthCooldown>0)lowHealthCooldown--;
            if(owner.statLife<owner.statLifeMax2*.25f && lowHealthCooldown==0)
            {lowHealthCooldown=1200;wasWorried=true;AlertTicks=90;Say(FamiliarSpeech.Hurt);}
            if(wasWorried && owner.statLife>owner.statLifeMax2*.65f)
            {wasWorried=false;Say(FamiliarSpeech.Recovered);}
            if(rainCooldown>0)rainCooldown--;
            bool raining=Main.raining && owner.ZoneOverworldHeight && !brain.BossActive;
            if(raining && !wasRaining && rainCooldown==0){rainCooldown=3600;Say(FamiliarSpeech.Rain);}
            wasRaining=raining;
            if(!brain.BossActive && movement.IdleTicks>data.Care.AttentionDelay && movement.IdleTicks<data.Care.IdleSleep && attentionCooldown==0)
            {attentionCooldown=1800;Say(FamiliarSpeech.NeedAttention);}
            if(movement.IdleTicks==data.Care.IdleSleep)Say(FamiliarSpeech.Sleep);
            if(Main.GameUpdateCount%30==0)p.netUpdate=true;
        }
        p.spriteDirection=state.Facing;
        if(!Main.dedServ && MemeTicks==0 && Task==FamiliarTask.Light && (p.owner!=Main.myPlayer || data.LightMode))Lighting.AddLight(p.Center,(p.owner==Main.myPlayer && data.Care.LanternTint!=FamiliarLanternTint.Amber?FamiliarCosmetics.Lantern(data.Care.LanternTint).ToVector3()*.92f:new Vector3(.92f,.72f,.39f))*(LightStrength/100f));
    }
    internal void CancelJob()
    {
        brain.CancelJob();Task=FamiliarTask.Follow;CarryType=0;
        if(Projectile.owner==Main.myPlayer)Main.player[Projectile.owner].GetModPlayer<FamiliarPlayer>().Work.Cancel();
        Projectile.netUpdate=true;
    }
    internal void PetClick()
    {
        if(Projectile.owner!=Main.myPlayer)return;
        var data=Main.player[Projectile.owner].GetModPlayer<FamiliarPlayer>();ulong now=Main.GameUpdateCount;
        // Extra clicks during the gag must not restart its clock or overlap the audio.
        if(MemeTicks>0)return;
        while(clicks.Count>0 && now-clicks.Peek()>FamiliarSettings.ClickWindow)clicks.Dequeue();
        if(data.MemeEnabled && memeCooldown==0)clicks.Enqueue(now);else clicks.Clear();
        if(data.MemeEnabled && memeCooldown==0 && clicks.Count>=FamiliarSettings.ClickThreshold)
        {
            MemeTicks=FamiliarSettings.MemeDuration;memeCooldown=FamiliarSettings.MemeCooldown;
            PetTicks=0;JoyTicks=0;AlertTicks=0;clicks.Clear();data.Work.Cancel();
            data.SortingRequested=false;data.SortAnchor=null;brain.CancelJob();Task=FamiliarTask.Follow;CarryType=0;
            Say(FamiliarSpeech.Meme,true);FamiliarMeme.Play(this);Projectile.netUpdate=true;return;
        }
        PetTicks=FamiliarSettings.PetDuration;data.PetBond();Say(FamiliarSpeech.Pet);
        Projectile.netUpdate=true;
    }
    internal void Warn(){AlertTicks=Math.Max(AlertTicks,60);Projectile.netUpdate=true;}
    internal void Joy(){JoyTicks=45;Projectile.netUpdate=true;}
    internal void Say(FamiliarSpeech speech,bool force=false)
    {
        var data=Main.player[Projectile.owner].GetModPlayer<FamiliarPlayer>();
        if(!force && MemeTicks>0)return;
        if(!dialogue.TryChoose(speech,data,brain.BossActive,force,out byte variant))return;
        Speech=speech;SpeechVariant=variant;
        SpeechTicks=speech==FamiliarSpeech.Meme?FamiliarSettings.MemeDuration:150;
        Projectile.netUpdate=true;
    }
    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((ushort)PetTicks);writer.Write((ushort)MemeTicks);writer.Write((ushort)JoyTicks);writer.Write((ushort)AlertTicks);
        writer.Write((byte)Speech);writer.Write((ushort)SpeechTicks);writer.Write((byte)Task);writer.Write(CarryType);writer.Write(SpeechVariant);writer.Write(LightStrength);writer.Write(FamiliarSkins.Index(Skin));
    }
    public override void ReceiveExtraAI(BinaryReader reader)
    {
        PetTicks=Math.Min((int)reader.ReadUInt16(),FamiliarSettings.PetDuration);
        MemeTicks=Math.Min((int)reader.ReadUInt16(),FamiliarSettings.MemeDuration);
        JoyTicks=Math.Min((int)reader.ReadUInt16(),90);AlertTicks=Math.Min((int)reader.ReadUInt16(),90);
        Speech=(FamiliarSpeech)reader.ReadByte();SpeechTicks=Math.Min((int)reader.ReadUInt16(),Speech==FamiliarSpeech.Meme?FamiliarSettings.MemeDuration:180);
        Task=(FamiliarTask)reader.ReadByte();CarryType=reader.ReadInt32();
        SpeechVariant=(byte)Math.Min((int)reader.ReadByte(),FamiliarDialogue.VariantCount-1);
        LightStrength=(byte)Math.Min((int)reader.ReadByte(),100);
        Skin=FamiliarSkins.At(reader.ReadByte());
        if(!Enum.IsDefined(typeof(FamiliarSpeech),Speech))Speech=FamiliarSpeech.None;
        if(!Enum.IsDefined(typeof(FamiliarTask),Task))Task=FamiliarTask.Follow;
        if(CarryType<0 || CarryType>=ItemLoader.ItemCount)CarryType=0;
    }
    public override bool PreDraw(ref Color lightColor)
    {
        if(state==null)return true;
        FamiliarVisuals.Draw(this,state,lightColor);return false;
    }
}
