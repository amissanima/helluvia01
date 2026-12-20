#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Configs;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaAmuletWardOrbProjectile
{
    private const int WhiteShots = 8, WhiteJump = 9, WhiteTelegraph = 30, WhiteLocked = 18, WhiteFire = 34;
    private const int WhiteCycle = WhiteJump + WhiteTelegraph + WhiteFire;
    private const int WhiteCrack = 24;
    private const int WhiteBreakAt = WhiteShots * WhiteCycle + WhiteCrack;
    private const int WhiteVerdictAt = WhiteBreakAt + 10 * 60;
    private const int WhiteGatherDuration = 148;
    private const int WhiteBlastAt = WhiteVerdictAt + WhiteGatherDuration;
    private const int WhiteBlastDuration = 44;
    private const int WhiteDockAt = WhiteBlastAt + WhiteBlastDuration;
    private const int WhiteDock = 36;
    private const int WhiteCooldown = 36 * 60;

    private const int WhiteWaveInterval = 112;
    private const int WhiteWaveTelegraph = 38;
    private const int WhiteWaveFire = 14;
    private const float WhiteLineSpacing = 310f;
    private const float WhiteLineHalfWidth = 14f;
    private const float WhiteBeamLength = 2400f;
    private const float WhiteCrossHalfWidth = 13f;
    private const float WhiteVerdictRayHalfWidth = 26f;
    private const float WhiteVerdictCoreRadius = 78f;

    private bool WhiteHunting => SlotIndex == 2 && Age > 0 && Age <= WhiteShots * WhiteCycle;
    private int WhiteStep => (Age - 1) % WhiteCycle;
    private bool WhiteFiring => WhiteHunting && WhiteStep >= WhiteJump + WhiteTelegraph;
    internal bool WhiteFieldActive => _fieldAnchored && SlotIndex == 2 && Age >= WhiteBreakAt && Age < WhiteBlastAt;
    internal bool WhiteGathering => _fieldAnchored && SlotIndex == 2 && Age >= WhiteVerdictAt && Age < WhiteBlastAt;
    internal bool WhiteHolding => _fieldAnchored && SlotIndex == 2 && Age >= WhiteVerdictAt - 1 && Age < WhiteDockAt;
    internal bool WhiteSpectacleVisible => _fieldAnchored && SlotIndex == 2 && Age >= WhiteBreakAt && Age < WhiteDockAt;
    internal float WhiteGatherProgress => Unit((Age - WhiteVerdictAt) / (float)WhiteGatherDuration);

    private bool WhiteWaveFiring
    {
        get
        {
            if (!WhiteFieldActive || WhiteGathering) return false;
            int local = (Age - WhiteBreakAt) % WhiteWaveInterval;
            return local >= WhiteWaveTelegraph && local < WhiteWaveTelegraph + WhiteWaveFire;
        }
    }

    private bool WhiteCanDamage => WhiteFiring || WhiteWaveFiring;

    internal void DebugStartWhite(string key, Player player)
    {
        _blastPlayed = false;
        _fieldAnchored = false;
        _fracturePlayed = false;

        if (key == "prism")
        {
            Projectile.Center = player.Center + new Vector2(280f * (player.direction >= 0 ? 1f : -1f), -90f);
            Projectile.ai[2] = WhiteShots * WhiteCycle;
        }
        else if (key == "verdict")
        {
            Projectile.Center = player.Center + new Vector2(260f * (player.direction >= 0 ? 1f : -1f), -70f);
            AnchorField(player.Center);
            _aim = (player.Center - _fracture).SafeNormalize(Vector2.UnitX).ToRotation() + MathHelper.Pi / 8f;
            Projectile.ai[2] = WhiteVerdictAt - 12;
        }
        else
        {
            Projectile.ai[2] = 0;
        }
        Projectile.netUpdate = true;
    }

    private void TickWhite(MinaTheWitchBoss boss, Vector2 orbit)
    {
        if (Age <= 0)
        {
            Projectile.Center = orbit;
            if (Age < 0) { Projectile.ai[2]++; return; }
            if (!boss.CanSendWard(2) || Main.netMode == NetmodeID.MultiplayerClient) return;
            boss.ClaimWardSlot(2);
        }

        Projectile.ai[2]++;

        if (WhiteHunting)
        {
            int step = WhiteStep;
            int shotIndex = (Age - 1) / WhiteCycle;
            if (boss.NPC.target >= Main.maxPlayers) return;
            Player target = Main.player[boss.NPC.target];

            if (step == 0)
            {
                _from = Projectile.Center;
                float angle = shotIndex * 2.399963f + Projectile.identity * 0.89f + 2.0f;
                _to = target.Center + angle.ToRotationVector2() * new Vector2(470f, 300f);
                _aim = (shotIndex % 2 == 0 ? 0f : MathHelper.PiOver4) + MathF.Sin(shotIndex * 1.7f) * 0.14f;
                Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
            }

            float t = Math.Clamp((step + 1f) / WhiteJump, 0f, 1f);
            Projectile.Center = Vector2.Lerp(_from, _to, 1f - MathF.Pow(1f - t, 3f));

            if (step == WhiteJump - 1)
                MinaTheWitchBoss.NeedlePath(_from, _to, palm: false, orb: true);

            if (step == WhiteJump + WhiteTelegraph - WhiteLocked && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.55f, Volume = 0.65f }, Projectile.Center);

            if (step == WhiteJump + WhiteTelegraph && !Main.dedServ)
            {
                bool reduce = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes;
                SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.88f, Pitch = 0.42f }, Projectile.Center);
                ShakeIvory(10f);
                ScreenPostProcessSystem.TriggerPixelSort(Projectile.Center, 0.84f, _aim, 0.14f, 0.22f, 0.18f);
                ScreenPostProcessSystem.TriggerEdgeDepth(Projectile.Center, 0.48f, 1.22f, 0.18f);
                if (!reduce)
                {
                    ScreenPostProcessSystem.TriggerNuclearBw(Projectile.Center, 0.78f, 5.6f, 0.30f, invert: (shotIndex % 2 == 1), decay: 0.24f);
                    if (shotIndex % 3 == 2)
                        ScreenPostProcessSystem.TriggerPureInvert(2);
                }

                var pal = EffectDrawing.MinaIvoryWardPalette.Default;
                for (int r = 0; r < 4; r++)
                {
                    EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 7, 14f, 36f,
                        pal.SeraphAzure, pal.PureWhite, minLife: 12, maxLife: 22,
                        coneAngle: _aim + r * MathHelper.PiOver2, coneSpread: 0.30f);
                }
            }
            return;
        }

        if (Age == WhiteShots * WhiteCycle + 1)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Player? target = boss.NPC.target < Main.maxPlayers ? Main.player[boss.NPC.target] : null;
                Vector2 anchor = target != null && target.active ? target.Center : Projectile.Center;
                Projectile.Center = anchor + new Vector2(0f, -210f);
                AnchorField(anchor);
                Projectile.netUpdate = true;
            }
            if (!Main.dedServ && _fieldAnchored)
                SoundEngine.PlaySound(SoundID.Shatter with { Pitch = 0.35f, Volume = 1.0f }, _fracture);
        }

        if (_fieldAnchored && Age == WhiteBreakAt && Main.netMode == NetmodeID.Server)
            Projectile.netUpdate = true;

        if (_fieldAnchored && !_fracturePlayed && !Main.dedServ && Age >= WhiteBreakAt && Age < WhiteBreakAt + 9)
        {
            _fracturePlayed = true;
            bool reduce = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes;
            ShakeIvory(16f);
            SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.28f, Volume = 1.15f }, _fracture);
            ScreenPostProcessSystem.TriggerFisheye(_fracture, -0.44f, 1.15f, 0.18f);
            ScreenPostProcessSystem.TriggerPixelSort(_fracture, 0.85f, MathHelper.PiOver4, 0.14f, 0.24f, 0.18f);
            if (!reduce)
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(210, 238, 255), 0.34f, 2, 16, _fracture);

            var pal = EffectDrawing.MinaIvoryWardPalette.Default;
            for (int i = 0; i < 24; i++)
            {
                float ang = i * MathHelper.TwoPi / 24f;
                EffectDrawing.SpawnParallaxNeedleWave(_fracture, 4, 16f, 56f, pal.SeraphAzure, pal.PureWhite,
                    drag: 0.94f, minLife: 18, maxLife: 36, lengthScale: 1.50f, coneAngle: ang, coneSpread: 0.26f);
            }
        }

        if (WhiteFieldActive)
        {
            boss.OpenIvorySky(Projectile.whoAmI);
            Projectile.Center = _fracture;

            if (Age == WhiteVerdictAt)
            {
                if (Main.netMode != NetmodeID.MultiplayerClient && boss.NPC.target < Main.maxPlayers)
                {
                    Player target = Main.player[boss.NPC.target];
                    _aim = (target.Center - _fracture).SafeNormalize(Vector2.UnitX).ToRotation() + MathHelper.Pi / 8f;
                    Projectile.netUpdate = true;
                }
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.12f, Volume = 1.15f }, _fracture);
                    ShakeIvory(10f);
                }
            }

            if (WhiteGathering && !Main.dedServ)
            {
                int gAge = Age - WhiteVerdictAt;
                bool reduce = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes;
                if (gAge is 42 or 84 or 122)
                {
                    ScreenPostProcessSystem.TriggerPixelSort(_fracture, 0.92f, _aim + MathHelper.PiOver4, 0.12f, 0.28f, 0.16f);
                    ScreenPostProcessSystem.TriggerEdgeDepth(_fracture, 0.62f, 1.25f, 0.16f);
                    if (!reduce)
                    {
                        ScreenPostProcessSystem.TriggerPureInvert(2);
                        ScreenPostProcessSystem.TriggerNuclearBw(_fracture, 0.90f, 6.0f, 0.34f, decay: 0.26f);
                    }
                }
            }

            if (!WhiteGathering && !Main.dedServ)
            {
                int local = (Age - WhiteBreakAt) % WhiteWaveInterval;
                if (local == WhiteWaveTelegraph)
                {
                    bool reduce = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes;
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.38f, Volume = 0.86f }, _fracture);
                    ShakeIvory(11f);
                    GetWhiteWaveGeometry((Age - WhiteBreakAt) / WhiteWaveInterval, out float wAng, out _, out _);
                    ScreenPostProcessSystem.TriggerPixelSort(_fracture, 0.90f, wAng, 0.12f, 0.26f, 0.17f);
                    ScreenPostProcessSystem.TriggerFisheye(_fracture, -0.26f, 1.15f, 0.18f);
                    if (!reduce)
                    {
                        ScreenPostProcessSystem.TriggerNuclearBw(_fracture, 0.82f, 5.8f, 0.30f, decay: 0.24f);
                        ScreenPostProcessSystem.TriggerPureInvert(2);
                    }
                }
            }
            return;
        }

        if (Age < WhiteBlastAt || !_fieldAnchored) return;

        if (Age < WhiteDockAt)
        {
            boss.OpenIvorySky(Projectile.whoAmI);
            if (Age == WhiteBlastAt && Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncProjectile, number: Projectile.whoAmI);
                ResolveWhiteVerdictBlast(boss);
            }

            if (!_blastPlayed && !Main.dedServ)
            {
                _blastPlayed = true;
                PlayWhiteVerdictBlast();
            }
            return;
        }

        float back = (Age - WhiteDockAt) / (float)WhiteDock;
        Projectile.Center = Vector2.SmoothStep(_fracture, orbit, Math.Clamp(back, 0f, 1f));
        if (back >= 1f)
        {
            Projectile.ai[2] = -WhiteCooldown;
            _fieldAnchored = false;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                boss.ReleaseWardSlot(2);
            Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
        }
    }

    private void GetWhiteWaveGeometry(int waveIndex, out float angle, out Vector2 dir, out Vector2 perp)
    {
        angle = waveIndex * (MathHelper.Pi / 3f) + 0.22f;
        dir = angle.ToRotationVector2();
        perp = new Vector2(-dir.Y, dir.X);
    }

    private bool WhiteColliding(Rectangle targetHitbox)
    {
        if (WhiteFiring)
        {
            for (int i = 0; i < 4; i++)
            {
                float ang = _aim + i * MathHelper.PiOver2;
                float cp = 0f;
                if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                    Projectile.Center, Projectile.Center + ang.ToRotationVector2() * WhiteBeamLength, WhiteCrossHalfWidth * 2f, ref cp))
                    return true;
            }
            return false;
        }

        if (WhiteWaveFiring)
        {
            int waveIdx = (Age - WhiteBreakAt) / WhiteWaveInterval;
            GetWhiteWaveGeometry(waveIdx, out _, out Vector2 dir, out Vector2 perp);
            for (int lane = -1; lane <= 1; lane++)
            {
                Vector2 lineCenter = _from + perp * (lane * WhiteLineSpacing);
                Vector2 start = lineCenter - dir * 1800f;
                Vector2 end = lineCenter + dir * 1800f;
                float cp = 0f;
                if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                    start, end, WhiteLineHalfWidth * 2f, ref cp))
                    return true;
            }
        }
        return false;
    }

    private bool InsideWhiteVerdictDanger(Rectangle targetHitbox)
    {
        Vector2 pCenter = targetHitbox.Center.ToVector2();
        if (Vector2.DistanceSquared(pCenter, _fracture) <= WhiteVerdictCoreRadius * WhiteVerdictCoreRadius)
            return true;

        for (int i = 0; i < 8; i++)
        {
            float ang = _aim + i * MathHelper.PiOver4;
            Vector2 end = _fracture + ang.ToRotationVector2() * WhiteBeamLength;
            float cp = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                _fracture, end, WhiteVerdictRayHalfWidth * 2f, ref cp))
                return true;
        }
        return false;
    }

    private void ResolveWhiteVerdictBlast(MinaTheWitchBoss boss)
    {
        ulong release = MinaRefugeHitPlayer.NewRelease();
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || player.creativeGodMode) continue;
            if (!InsideWhiteVerdictDanger(player.Hitbox)) continue;

            int damage = Projectile.damage * 3;
            int direction = Math.Sign(player.Center.X - _fracture.X);
            if (direction == 0) direction = 1;

            if (Main.netMode == NetmodeID.SinglePlayer)
                player.GetModPlayer<MinaRefugeHitPlayer>().Apply(release, boss.NPC.whoAmI, damage, direction);
            else
            {
                var packet = Mod.GetPacket();
                packet.Write((byte)global::helluvia01.ModPacketType.MinaRefugeHit);
                packet.Write(release);
                packet.Write((short)boss.NPC.whoAmI);
                packet.Write(damage);
                packet.Write((sbyte)direction);
                packet.Send(player.whoAmI);
            }
        }
    }

    private void PlayWhiteVerdictBlast()
    {
        bool reduce = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes;
        ShakeIvory(28f);
        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 1.25f }, _fracture);
        SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.45f, Volume = 1.10f }, _fracture);

        ScreenPostProcessSystem.TriggerFisheye(_fracture, -0.52f, 1.22f, 0.14f);
        ScreenPostProcessSystem.TriggerPixelSort(_fracture, 0.96f, _aim, 0.12f, 0.26f, 0.15f);
        if (!reduce)
        {
            ScreenPostProcessSystem.TriggerPureInvert(4);
            ScreenPostProcessSystem.TriggerNuclearBw(_fracture, 0.98f, 6.2f, 0.38f, decay: 0.18f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, 0.42f, 1, 18, _fracture);
        }

        var pal = EffectDrawing.MinaIvoryWardPalette.Default;
        for (int i = 0; i < 8; i++)
        {
            float ang = _aim + i * MathHelper.PiOver4;
            EffectDrawing.SpawnParallaxNeedleWave(_fracture, 10, 20f, 68f,
                i % 2 == 0 ? pal.SeraphAzure : pal.IvoryGold, pal.PureWhite,
                drag: 0.94f, minLife: 16, maxLife: 32, lengthScale: 1.65f,
                coneAngle: ang, coneSpread: 0.22f);
        }
    }

    private void ShakeIvory(float power) =>
        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_fracture, Vector2.UnitY,
            power, 14f, 16, 2600f, "MinaIvory"));

    internal void DrawWhiteSpectacle(SpriteBatch sb, Matrix transform)
    {
        if (!WhiteSpectacleVisible) return;

        var pal = EffectDrawing.MinaIvoryWardPalette.Default;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 origin = _fracture - Main.screenPosition;
        bool exploding = Age >= WhiteBlastAt;
        bool gathering = WhiteGathering;

        if (!exploding)
        {
            float pull = gathering ? MathF.Pow(WhiteGatherProgress, 1.8f) : 0f;
            float orbitR = MathHelper.Lerp(460f, 36f, pull);
            float spin = time * (gathering ? 1.85f : 0.45f);
            float appear = Math.Clamp((Age - WhiteBreakAt) / 18f, 0f, 1f);

            Span<Vector2> prismScreens = stackalloc Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float a = spin + i * (MathHelper.TwoPi / 6f);
                prismScreens[i] = origin + a.ToRotationVector2() * orbitR;
            }

            for (int i = 0; i < 6; i++)
            {
                Vector2 a = prismScreens[i];
                Vector2 b = prismScreens[(i + 1) % 6];
                MinaTheWitchBoss.Stroke(sb, a, b, 1.8f, EffectDrawing.Emission(pal.SeraphAzure, 0.48f * appear));
                if (gathering)
                    MinaTheWitchBoss.Stroke(sb, origin, a, 2.4f, EffectDrawing.Emission(pal.PureWhite, 0.78f * WhiteGatherProgress));

                EffectDrawing.DrawSharpCrossFlare(a, spin + i, 0.16f, 52f + 30f * pull, 5.5f,
                    pal.SlateShadow, pal.SeraphAzure, pal.PureWhite, 0.90f * appear, 0.65f);
            }
        }

        if (!gathering && !exploding)
        {
            int fieldAge = Age - WhiteBreakAt;
            int waveIdx = fieldAge / WhiteWaveInterval;
            int local = fieldAge % WhiteWaveInterval;
            if (local < WhiteWaveTelegraph + WhiteWaveFire)
            {
                bool firing = local >= WhiteWaveTelegraph;
                float chargeT = firing ? 1f : Unit(local / (float)WhiteWaveTelegraph);
                float fireFade = firing ? Unit(1f - (local - WhiteWaveTelegraph) / (float)WhiteWaveFire) : 0f;
                GetWhiteWaveGeometry(waveIdx, out float ang, out Vector2 dir, out Vector2 perp);

                for (int lane = -1; lane <= 1; lane++)
                {
                    Vector2 startW = _from + perp * (lane * WhiteLineSpacing) - dir * 1800f;
                    EffectDrawing.DrawMinaIvoryVerdictLine(
                        sb, startW, ang, 3600f, WhiteLineHalfWidth, chargeT, firing, fireFade,
                        seed: waveIdx * 7.3f + lane * 2.9f, transformMatrix: transform
                    );
                }
            }

            EffectDrawing.DrawExactHazardRing(sb, _fracture, 64f, 3.5f, time * 0.9f, 0.75f, false,
                pal.SlateShadow, pal.SeraphAzure, pal.PureWhite, transform);
            return;
        }

        float blastT = exploding ? Unit((Age - WhiteBlastAt) / (float)WhiteBlastDuration) : 0f;
        float fireFadeFinal = exploding ? MathF.Pow(1f - blastT, 1.25f) : 0f;
        float gatherT = gathering ? WhiteGatherProgress : 1f;

        if (gathering)
        {
            EffectDrawing.DrawGodRayPillar(
                worldBasePos: _fracture + new Vector2(0f, 35f),
                heightPx: MathHelper.Lerp(180f, 520f, gatherT),
                baseWidthPx: MathHelper.Lerp(64f, 140f, gatherT),
                directionAngle: -MathHelper.PiOver2,
                spreadAngle: 0.22f,
                rayDensity: 14f,
                darkColor: pal.SlateShadow,
                primaryColor: pal.SeraphAzure,
                coreColor: pal.PureWhite,
                intensity: 0.78f * gatherT,
                transformMatrix: transform
            );

            EffectDrawing.DrawExactHazardRing(
                sb, _fracture, WhiteVerdictCoreRadius, 5.5f, -time * 1.8f,
                0.92f, armed: gatherT > 0.65f,
                pal.SlateShadow, pal.IvoryGold, pal.PureWhite, transform
            );

            EffectDrawing.DrawRunicArc(
                sb, origin, "VERDICT AXIOM ",
                WhiteVerdictCoreRadius + 24f, time * 1.4f,
                16f, 2.8f, pal.SlateShadow, pal.SeraphAzure, pal.PureWhite, 0.94f,
                fullCircle: true, outwardRaysIntensity: 0.45f
            );
        }

        EffectDrawing.DrawMinaIvoryRayCross(
            sb: sb,
            originWorld: _fracture,
            baseAngle: _aim,
            rayCount: 8,
            beamLengthPx: WhiteBeamLength,
            beamHalfWidthPx: WhiteVerdictRayHalfWidth,
            chargeT: gatherT,
            locked: gathering && gatherT >= 0.45f,
            firing: exploding,
            fireFade: fireFadeFinal,
            seed: Projectile.whoAmI * 4.7f,
            transformMatrix: transform
        );

        if (exploding)
        {
            EffectDrawing.DrawSeraphicStarburstAndRunes(
                screenCenter: origin,
                progress: blastT,
                maxRayLengthPx: 380f,
                darkColor: pal.SlateShadow,
                primaryColor: pal.IvoryGold,
                secondaryColor: pal.SeraphAzure,
                coreColor: pal.PureWhite,
                intensity: 1.45f,
                grandFinale: true
            );
        }
    }

    private void DrawWhiteWard(SpriteBatch sb)
    {
        if (WhiteSpectacleVisible)
        {
            if (Main.drawToScreen)
                DrawWhiteSpectacle(sb, Main.GameViewMatrix.TransformationMatrix);
            return;
        }

        if (WhiteHunting && WhiteStep >= WhiteJump)
        {
            bool locked = WhiteStep >= WhiteJump + WhiteTelegraph - WhiteLocked;
            float chargeT = WhiteFiring ? 1f : Unit((WhiteStep - WhiteJump) / (float)WhiteTelegraph);
            float fireFade = WhiteFiring ? Unit(1f - (WhiteStep - WhiteJump - WhiteTelegraph) / (float)WhiteFire) : 0f;

            EffectDrawing.DrawMinaIvoryRayCross(
                sb: sb,
                originWorld: Projectile.Center,
                baseAngle: _aim,
                rayCount: 4,
                beamLengthPx: WhiteBeamLength,
                beamHalfWidthPx: WhiteCrossHalfWidth,
                chargeT: chargeT,
                locked: locked,
                firing: WhiteFiring,
                fireFade: fireFade,
                seed: Projectile.whoAmI * 2.3f + (Age / WhiteCycle) * 5.1f
            );
        }

        Vector2 sc = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        var pal = EffectDrawing.MinaIvoryWardPalette.Default;
        float charge = WhiteHunting ? Math.Clamp((WhiteStep - WhiteJump) / (float)WhiteTelegraph, 0f, 1f) : 0.45f;
        float size = WhiteHunting ? 48f + 12f * charge : 42f;

        EffectDrawing.DrawSolarPlanetSphere(sb, Projectile.Center, size, charge, 6.2f,
            new Color(83, 88, 115), new Color(214, 224, 255), Color.White, 1f);
        EffectDrawing.DrawSphericalLightningCage(sb, sc, size * 0.57f, time * 2.1f, 3.4f,
            frontHalf: true, darkColor: pal.SlateShadow, glowColor: pal.SeraphAzure, coreColor: Color.White,
            arcCount: 3, opacity: 0.87f, thicknessPx: 1.6f);

        if (Age > WhiteShots * WhiteCycle && Age < WhiteBreakAt)
        {
            float split = (Age - WhiteShots * WhiteCycle) / (float)WhiteCrack;
            Ring(sb, sc, 165f * (1f - split) + 28f, 0.85f, time * 2.4f, pal.IvoryGold, split);
            EffectDrawing.DrawSharpCrossFlare(sc, -time, 0.16f, 175f * split, 10f,
                pal.SlateShadow, pal.SeraphAzure, pal.PureWhite, split);
        }
    }
}
