using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.ModLoader;
using Terraria;
using System.Collections.Immutable;
using Microsoft.Xna.Framework;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Familiar;

// Keep the legacy Pose enum and the seal's profile intact. Extra clips belong to this skin.
public static class FamiliarPose
{
    public const Pose Walk = Pose.FirstTrick;
    public const Pose Sit = (Pose)((int)Pose.FirstTrick + 1);
    public const Pose Investigate = (Pose)((int)Pose.FirstTrick + 2);
    public const Pose Alert = (Pose)((int)Pose.FirstTrick + 3);
    public const Pose Joy = (Pose)((int)Pose.FirstTrick + 4);
    public const Pose Eat = (Pose)((int)Pose.FirstTrick + 5);
    public const Pose Grumble = (Pose)((int)Pose.FirstTrick + 6);
    public const Pose Groom = (Pose)((int)Pose.FirstTrick + 7);
    public const Pose Stretch = (Pose)((int)Pose.FirstTrick + 8);
    public const Pose Rest = (Pose)((int)Pose.FirstTrick + 9);
    public const Pose Peek = (Pose)((int)Pose.FirstTrick + 10);
}

public sealed record FamiliarSkin(string Id, string AssetPrefix, PetProfile Profile)
{
    public string NameKey { get; init; } = "SkinName";
    public string Prop(string mod, string name) => mod + "/" + Profile.Folder + "/" + AssetPrefix + "_" + name;
    public string UI(string mod, string name) => mod + "/" + Profile.Folder + "/UI/" + name;
}

public static partial class FamiliarSkins
{
    public const string DefaultId = "munchkin_tabby";
    public static readonly FamiliarSkin Munchkin = new(DefaultId, "Munchkin", CreateMunchkin());
    public const string ManulId = "manul";
    public static readonly FamiliarSkin Manul = new(ManulId,"Manul",CreateManul()) { NameKey = "ManulSkinName" };
    // Append new registered skins here; never reorder existing entries within a release.
    public const string WeaselId = "white_weasel";
    public static readonly FamiliarSkin Weasel = new(WeaselId,"Weasel",CreateWeasel()) { NameKey = "WeaselSkinName" };
    public static readonly ImmutableArray<FamiliarSkin> Ordered=ImmutableArray.Create(Munchkin,Manul,Weasel);
    public static readonly ImmutableDictionary<string,FamiliarSkin> Available =
        Ordered.ToImmutableDictionary(x=>x.Id,StringComparer.Ordinal);
    public static byte Index(FamiliarSkin skin)=>(byte)Math.Max(0,Ordered.IndexOf(skin));
    public static FamiliarSkin At(int index)=>index>=0&&index<Ordered.Length?Ordered[index]:Munchkin;
    internal static void Validate(string mod)
    {
        if(Ordered.Length>256)throw new InvalidOperationException("Too many familiar skins");
        foreach(var skin in Ordered)
        {
            if(skin.Profile.Hitbox!=Munchkin.Profile.Hitbox)throw new InvalidOperationException("Cosmetic skins must share the familiar hitbox: "+skin.Id);
            foreach(var required in Munchkin.Profile.Clips.Keys)
                if(!skin.Profile.Clips.ContainsKey(required))throw new InvalidOperationException("Missing pose: "+skin.Id+" / "+required);
            foreach(var pair in skin.Profile.Clips)
            {
                var pose=pair.Key;var clip=pair.Value;
                var asset=ModContent.Request<Texture2D>(skin.Profile.Path(mod,pose),AssetRequestMode.ImmediateLoad);
                if(asset.Width()!=clip.Width||asset.Height()!=clip.Height*clip.Frames)throw new InvalidOperationException("Invalid familiar skin sheet: "+skin.Id+" / "+clip.Name);
            }
        }
    }
    public static FamiliarSkin Resolve(string id) => id != null && Available.TryGetValue(id,out var skin) ? skin : Munchkin;
    private static PetProfile CreateManul()
    {
        PetClip Clip(string name,int frames,int delay,bool loop=true)=>new("Manul_"+name,96,72,frames,delay,loop,new(48,64));
        var clips=new Dictionary<Pose,PetClip> {
            [Pose.Idle]=Clip("Idle",4,28),[Pose.Turn]=Clip("Idle",4,8,false),
            [Pose.HopPrepare]=Clip("HopPrepare",3,4,false),[Pose.Hop]=Clip("Hop",4,5,false),
            [Pose.Land]=Clip("Land",3,5,false),[Pose.Stop]=Clip("Land",3,5,false),
            [Pose.Run]=Clip("Run",6,3),[Pose.Swim]=Clip("Swim",6,7),[Pose.Sleep]=Clip("Sleep",4,24),
            [Pose.Petted]=Clip("Petted",5,12,false),[Pose.Fly]=Clip("Fly",4,10),[Pose.Fallback]=Clip("Idle",4,28),
            [FamiliarPose.Walk]=Clip("Walk",8,4),[FamiliarPose.Sit]=Clip("Sit",3,28),
            [FamiliarPose.Investigate]=Clip("Investigate",4,10),[FamiliarPose.Alert]=Clip("Alert",3,10,false),
            [FamiliarPose.Joy]=Clip("Joy",3,12,false),[FamiliarPose.Eat]=Clip("Eat",5,9),
            [FamiliarPose.Grumble]=Clip("Grumble",4,12,false),[FamiliarPose.Groom]=Clip("Groom",5,8,false),
            [FamiliarPose.Stretch]=Clip("Stretch",5,5,false),[FamiliarPose.Rest]=Clip("Rest",4,16,false),
            [Pose.Item]=new("Manul_Item",32,32,1,1,false,new(16,16)),
            [Pose.Buff]=new("Manul_Buff",32,32,1,1,false,new(16,16))
        };
        return new("Content/Pets/Familiar/Skins/Manul/Assets",clips.ToImmutableDictionary(),new Point(34,22),
            new(Rest:56,Trail:70,RunDistance:106,FlightDistance:280,RescueDistance:1500),
            new(Gravity:.56f,Height:26,StepHeight:50,Speed:3.0f,RunSpeed:9.5f,Steering:.46f),
            new(15,.095f,.65f,48,-12),new(8,.075f,.4f,48,4),new(IdleDelay:90,SleepDelay:720),
            new VisualSettings(Scale:.67f){ParticlesEnabled=false},new(),new ManulPersonality());
    }
    private static PetProfile CreateMunchkin()
    {
        PetClip Clip(string name, int frames, int delay, bool loop = true) => new("Munchkin_" + name, 96, 72, frames, delay, loop, new(48, 64));
        var clips = new Dictionary<Pose, PetClip> {
            [Pose.Idle] = Clip("Idle",1,14), [Pose.Turn] = Clip("Idle",1,4,false),
            [Pose.HopPrepare] = Clip("HopPrepare",1,4,false), [Pose.Hop] = Clip("Hop",3,5,false),
            [Pose.Land] = Clip("Land",2,5,false), [Pose.Run] = Clip("Run",5,5),
            [Pose.Stop] = Clip("Land",2,5,false), [Pose.Swim] = Clip("Walk",12,6),
            [Pose.Sleep] = Clip("Sleep",2,20), [Pose.Petted] = Clip("Petted",2,12,false),
            [Pose.Fly] = Clip("Fly",2,10), [Pose.Fallback] = Clip("Idle",1,14),
            [FamiliarPose.Walk] = Clip("Walk",12,6), [FamiliarPose.Sit] = Clip("Sit",2,15),
            [FamiliarPose.Investigate] = Clip("Investigate",3,8), [FamiliarPose.Alert] = Clip("Alert",2,9,false),
            [FamiliarPose.Joy] = Clip("Joy",1,18,false),
            [Pose.Item] = new("Munchkin_Item",32,32,1,1,false,new(16,16)),
            [Pose.Buff] = new("Munchkin_Buff",32,32,1,1,false,new(16,16))
        };
        return new("Content/Pets/Familiar/Skins/Munchkin/Assets", clips.ToImmutableDictionary(), new Point(34,22),
            new(Rest:48, Trail:64, RunDistance:120, FlightDistance:280, RescueDistance:1500),
            new(Gravity:.42f, Height:32, StepHeight:50, Speed:3.4f, RunSpeed:9.5f, Steering:.55f),
            new(15,.095f,.65f,48,-12), new(8,.075f,.4f,48,4), new(IdleDelay:240,SleepDelay:900),
            new VisualSettings(Scale:.67f) { ParticlesEnabled = false }, new(), new FamiliarPersonality());
    }
}

internal sealed class FamiliarPersonality : IPetBehavior
{
    public Pose Choose(in PetContext context) => FamiliarPose.Sit;
}

internal sealed class ManulPersonality : IPetBehavior
{
    public Pose Choose(in PetContext context)=>FamiliarPose.Rest;
}
