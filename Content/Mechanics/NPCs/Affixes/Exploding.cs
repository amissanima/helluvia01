using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;

public class Exploding : MonsterAffix
{
    private int _explosionDamage;

    public override Color? TintColor => new Color(255, 100, 100);

    // Есть поле _explosionDamage, поэтому для каждого моба создаём свой экземпляр

    public override void OnSpawn(NPC npc)
    {
        _explosionDamage = (int)(npc.damage * 1.5f);
    }

    public override void OnKill(NPC npc)
    {
        // Спавним взрыв только на сервере / в одиночной игре
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int proj = Projectile.NewProjectile(
            npc.GetSource_Death(),
            npc.Center,
            Vector2.Zero,
            ProjectileID.Grenade,
            _explosionDamage,
            10f,
            Main.myPlayer
        );

        if (Main.projectile.IndexInRange(proj))
        {
            Projectile p = Main.projectile[proj];
            p.alpha = 255;
            p.hostile = true;
            p.friendly = false;
            p.timeLeft = 2;
            p.netUpdate = true;
            p.Kill(); // Мгновенная детонация на сервере с корректной рассылкой эффектов клиентам
        }
    }
}
