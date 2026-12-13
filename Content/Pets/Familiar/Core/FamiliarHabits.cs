using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Familiar;

// Session-local preferences only: no adventure history or world coordinates in saves.
internal sealed class FamiliarHabits
{
    public Vector2? RestPoint {get;private set;}
    private ulong nextContext,nextHomeCheck;
    private int awayChecks;
    private bool homeKnown,wasHome;
    private int stationary;
    private bool snow,night,water,lava;
    public void Reset(){RestPoint=null;nextContext=0;stationary=0;snow=night=water=lava=false;nextHomeCheck=0;awayChecks=0;homeKnown=wasHome=false;}
    public bool Mark(FamiliarPlayer data)
    {
        if(data.ActivePet is not {} pet || !pet.Projectile.tileCollide || !PetContext.Supported(pet.Projectile) ||
            pet.Projectile.Distance(data.Player.Center)>160 || pet.Projectile.wet)return false;
        RestPoint=pet.Projectile.Center;return true;
    }
    public void Clear(){RestPoint=null;}
    public bool TryRest(FamiliarPlayer data,FamiliarPet pet,out Vector2 target)
    {
        target=RestPoint??Vector2.Zero;
        if(!RestPoint.HasValue||!data.Care.Habits||data.Quiet||data.Care.Autonomy==0||Main.playerInventory||data.JournalOpen||Main.drawingPlayerChat||stationary<90||
            data.Player.Distance(target)>160||data.Player.wet||pet.Projectile.wet)return false;
        var p=pet.Projectile;var topLeft=target-new Vector2(p.width,p.height)*.5f;
        if(Collision.SolidCollision(topLeft,p.width,p.height)||Collision.TileCollision(topLeft,Vector2.UnitY*2,p.width,p.height).Y>=2)return false;
        return true;
    }
    public void Tick(FamiliarPet pet,FamiliarPlayer data)
    {
        var owner=data.Player;
        bool free=!Main.playerInventory&&!data.JournalOpen&&!Main.drawingPlayerChat&&!data.LightMode&&!data.StayMode&&
            !pet.Brain.BossActive&&!data.Bosses.Active&&pet.MemeTicks==0;
        stationary=free && owner.velocity.LengthSquared()<.12f?System.Math.Min(stationary+1,1800):0;
        // Use the existing special-chest definition of a base, or a marked rest site.
        // Sample every 2 seconds; require 16 seconds away before a return greeting.
        if(pet.IsManul && free && Main.GameUpdateCount>=nextHomeCheck)
        {
            nextHomeCheck=Main.GameUpdateCount+120;
            bool home=(RestPoint.HasValue && owner.Distance(RestPoint.Value)<480) || FamiliarStorage.Nearby(owner.Center).Count>0;
            if(home)
            {
                if(homeKnown && !wasHome && awayChecks>=8)pet.Say(FamiliarSpeech.ManulHome,true);
                homeKnown=true;wasHome=true;awayChecks=0;
            }
            else {wasHome=false;awayChecks=System.Math.Min(8,awayChecks+1);}
        }
        if(Main.GameUpdateCount<nextContext)return;
        nextContext=Main.GameUpdateCount+30;
        bool s=owner.ZoneSnow,n=!Main.dayTime&&owner.ZoneOverworldHeight,w=owner.wet&&!owner.lavaWet,l=owner.lavaWet;
        if(data.Care.Habits&&!data.Quiet&&free)
        {
            if(l&&!lava){pet.Warn();pet.Say(FamiliarSpeech.Lava);}
            else if(w&&!water)pet.Say(FamiliarSpeech.Water);
            else if(s&&!snow)pet.Say(FamiliarSpeech.Snow);
            else if(n&&!night)pet.Say(FamiliarSpeech.Night);
        }
        if(free){snow=s;night=n;water=w;lava=l;}
    }
}
