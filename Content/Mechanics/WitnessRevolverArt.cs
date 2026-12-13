using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;

namespace helluvia01.Content.Mechanics;

internal static class WitnessRevolverArt
{
    internal static float Scale => Items.TheLastWitness.Settings.GunScale;
    // Координаты рукояти и среза ствола измерены на исходных холстах каждого кадра.
    internal static readonly Vector2[] FireGrip = { new(40,145), new(42,143), new(48,144), new(50,143), new(43,137), new(39,135), new(32,144) };
    internal static readonly Vector2[] FireMuzzle = { new(214,78), new(210,59), new(199,24), new(201,26), new(212,51), new(215,54), new(201,66) };
    internal static readonly Vector2[] ReloadGrip = { new(40,102),new(41,101),new(40,104),new(39,105),new(31,105),new(27,106),new(22,106) };
    internal static readonly Vector2[] FlashOrigin = { new(42,10),new(42,16),new(47,35),new(46,34),new(103,34),new(98,35) };

    internal static Vector2 Hand(Player p, Vector2 aim, bool pose)
    {
        float angle = (aim.ToRotation() - p.fullRotation) * p.gravDir - MathHelper.PiOver2;
        if (pose) p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle);
        Vector2 hand = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, angle);
        if (p.gravDir < 0) hand.Y = 2 * p.Center.Y - hand.Y;
        return p.RotatedRelativePoint(hand);
    }

    internal static Vector2 Offset(Vector2 local, float rotation, bool flip) =>
        new Vector2(local.X, flip ? -local.Y : local.Y).RotatedBy(rotation);

    internal static Vector2 ShotOrigin(Player player, Vector2 aim)
    {
        bool flip = aim.X < 0 ^ player.gravDir < 0;
        Vector2 muzzle = Hand(player, aim, false) - aim * 3
            + Offset((FireMuzzle[0]-FireGrip[0])*Scale,aim.ToRotation(),flip);
        return Collision.CanHitLine(player.Center,1,1,muzzle,1,1) ? muzzle : player.Center;
    }

    internal static void Draw(Texture2D metal, Vector2 grip, Vector2 hand, float rot, bool flip,
        Color light, float intensity, float flash, float barrelAngle, List<DrawData> cache = null)
    {
        var effects = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        void Emit(DrawData data)
        {
            if (cache == null) data.Draw(Main.spriteBatch);
            else cache.Add(data);
        }

        float erosion = MathHelper.SmoothStep(0,1,Math.Clamp((intensity-.50f)/.48f,0,1));
        // Маска съедает металл от ствола к рукояти. Соседние полосы имеют разные
        // границы, закреплённые за спрайтом при отдаче, отражении и повороте.
        int rowHeight = erosion > 0 ? 9 : metal.Height;
        for (int y=0;y<metal.Height;y+=rowHeight)
        {
            int h = Math.Min(rowHeight, metal.Height-y);
            float edge = 1-erosion + MathF.Sin(y*1.37f)*.11f*4*erosion*(1-erosion);
            int w = Math.Clamp((int)MathF.Round(metal.Width*edge),0,metal.Width);
            if (w == 0) continue;
            Vector2 pivot = new(grip.X, flip ? y+h-grip.Y : grip.Y-y);
            Emit(new DrawData(metal,hand,new Rectangle(0,y,w,h),light,rot,pivot,Scale,effects,0));
        }
        float ink = Math.Min(1, flash*.8f + Math.Max(0,(intensity-.22f)*1.45f));
        if (ink <= .005f) return;
        int phase = Math.Clamp(1+(int)(intensity*5.99f),1,6);
        bool alternate = intensity > .88f && Main.GameUpdateCount / 20 % 3 == 1;
        var outline = WitnessArt.Get(alternate ? $"weapon/distortion_alt/outline_{phase+1:00}" : $"weapon/distortion/outline_{phase:00}");
        float scale = 45f / outline.Width;
        Vector2 origin = outline.Size()*new Vector2(.15f,flip ? .21f : .79f);
        Vector2 offset = Offset(new Vector2(1,-2)*(1-erosion),rot,flip);
        Emit(new DrawData(outline,hand+offset,null,Color.White*ink,rot+(flip ? -barrelAngle : barrelAngle),
            origin,scale,effects,0));
    }
}
