#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

public enum BenedictionBellColor : byte
{
    White = 0,
    Azure = 1,
    Gold = 2
}

/// <summary>
/// Управляет полной механикой соборного лука Benediction:
/// - 3 высокоскоростные ангельские сферы-колокола (Белая, Лазурная, Золотая), крутящиеся в коллизии врага;
/// - 4 точные музыкальные комбинации (Атакующая, Защитная, Проворная, Веры) с баффами игроку и союзникам;
/// - ПКМ-остановка вращения сфер на 8с (200 MP, 30с КД);
/// - Автоматическое наложение и обновление всех 3 гимнов-баффов (20с)!
/// </summary>
public sealed class BenedictionPlayer : ModPlayer
{
    // Точные 4 комбинации по ТЗ:
    // 1. Атакующая (5): Белая - Белая - Лазурная - Золотая - Белая
    private static readonly BenedictionBellColor[] ComboAttack =
        { BenedictionBellColor.White, BenedictionBellColor.White, BenedictionBellColor.Azure, BenedictionBellColor.Gold, BenedictionBellColor.White };

    // 2. Защитная (5): Лазурная - Белая - Лазурная - Белая - Лазурная
    private static readonly BenedictionBellColor[] ComboDefense =
        { BenedictionBellColor.Azure, BenedictionBellColor.White, BenedictionBellColor.Azure, BenedictionBellColor.White, BenedictionBellColor.Azure };

    // 3. Проворная (6): Белая - Белая - Белая - Лазурная - Золотая - Белая
    private static readonly BenedictionBellColor[] ComboAgile =
        { BenedictionBellColor.White, BenedictionBellColor.White, BenedictionBellColor.White, BenedictionBellColor.Azure, BenedictionBellColor.Gold, BenedictionBellColor.White };

    // 4. Веры (6): Лазурная - Лазурная - Белая - Лазурная - Золотая - Золотая
    private static readonly BenedictionBellColor[] ComboFaith =
        { BenedictionBellColor.Azure, BenedictionBellColor.Azure, BenedictionBellColor.White, BenedictionBellColor.Azure, BenedictionBellColor.Gold, BenedictionBellColor.Gold };

    private static readonly BenedictionBellColor[][] AllCombos = { ComboAttack, ComboDefense, ComboAgile, ComboFaith };

    private readonly BenedictionBellColor[] _sequence = new BenedictionBellColor[6];
    private int _sequenceLen;

    private int _targetNpcIndex = -1;
    private float _orbitAngle;
    private int _freezeTicks; // ПКМ: остановка вращения на 8 сек (480 тиков)
    private readonly Vector2[] _bellWorldPos = new Vector2[3];
    private readonly float[] _bellFlash01 = new float[3];
    private int _hoveredBell = -1;

    // 3 командных гимн-баффа (каждый по 20 сек = 1200 тиков!)
    private int _defenseHymnTicks;
    private int _agileHymnTicks;
    private int _faithHymnTicks;

    // Внутренние трекеры для Agile-рывка и Faith-регена маны / отката банок HP
    private bool _wasDashing;
    private int _dashExtendTicks;
    private int _prevDashDelay;
    private int _faithManaTickAccum;
    private int _faithSicknessTickAccum;

    public bool IsHoldingBenediction =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Benediction>()
        && Player.TryGetModPlayer(out RighteousnessPlayer rp)
        && rp.MeetsRighteousnessRank(AlignmentPhase.Sanctified);

    public bool HasActiveTarget => _targetNpcIndex >= 0 && TryGetTargetNpc(out _);
    public bool IsFreezeActive => _freezeTicks > 0;
    public int FreezeRemainingTicks => _freezeTicks;
    public float FreezeRemaining01 => Math.Clamp(_freezeTicks / 480f, 0f, 1f);
    public int HoveredBellIndex => _hoveredBell;

    public int SequenceLength => _sequenceLen;
    public ReadOnlySpan<BenedictionBellColor> CurrentSequence => _sequence.AsSpan(0, _sequenceLen);
    public ReadOnlySpan<Vector2> BellWorldPositions => _bellWorldPos;
    public ReadOnlySpan<float> BellFlashIntensities => _bellFlash01;

    public bool HasDefenseHymn => _defenseHymnTicks > 0;
    public bool HasAgileHymn => _agileHymnTicks > 0;
    public bool HasFaithHymn => _faithHymnTicks > 0;
    public bool HasAnyHymnActive => _defenseHymnTicks > 0 || _agileHymnTicks > 0 || _faithHymnTicks > 0;
    public int DefenseHymnTicks => _defenseHymnTicks;
    public int AgileHymnTicks => _agileHymnTicks;
    public int FaithHymnTicks => _faithHymnTicks;

    private BenedictionProfile GetConfig() =>
        BowWeaponProfile.For(ModContent.ItemType<Benediction>())?.Benediction ?? new BenedictionProfile();

    public bool TryGetTargetNpc(out NPC? npc)
    {
        if (_targetNpcIndex >= 0 && _targetNpcIndex < Main.maxNPCs)
        {
            NPC cand = Main.npc[_targetNpcIndex];
            if (cand.active && !cand.friendly && !cand.dontTakeDamage && cand.life > 0)
            {
                npc = cand;
                return true;
            }
        }
        npc = null;
        return false;
    }

    public void ApplyHymnBuffFromAlly(byte hymnKind, int durationTicks)
    {
        if (hymnKind == 2)
            _defenseHymnTicks = Math.Max(_defenseHymnTicks, durationTicks);
        else if (hymnKind == 3)
            _agileHymnTicks = Math.Max(_agileHymnTicks, durationTicks);
        else if (hymnKind == 4)
            _faithHymnTicks = Math.Max(_faithHymnTicks, durationTicks);
    }

    public void TriggerTimeFreeze(BenedictionProfile cfg)
    {
        _freezeTicks = Math.Max(60, cfg.RmbFreezeDurationTicks); // 480 тиков = 8.0 сек!
        Vector2 fxCenter = TryGetTargetNpc(out NPC? target) && target != null ? target.Center : Player.MountedCenter;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.35f, Volume = 1.0f }, fxCenter);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.25f, Volume = 0.90f }, Player.Center);
            EffectDrawing.SpawnBenedictionTimeFreeze(fxCenter, Player.MountedCenter);
            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(Player.Hitbox, new Color(165, 232, 255), "CHIME STASIS! (8.0s)", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(Player, fxCenter, -0.28f, 0.80f, 0.16f, Player.HeldItem, 0.96f);
                WeaponScreenEffectSystem.AddCameraPunch(Player, fxCenter, Vector2.Zero, 6.2f, 11f, 8, 1300f, "BeneFreeze", Player.HeldItem, 0.96f);
            }
        }
    }

    /// <summary>
    /// Мгновенная активация колокола при клике ЛКМ белоснежным крестом (вызывается из Benediction.Shoot после оплаты 50 маны!).
    /// </summary>
    public void HandleLmbClickAtCursor(int weaponBaseDamage, float knockback, BenedictionProfile cfg)
    {
        Vector2 cursorWorld = Main.MouseWorld;
        Vector2 bowMuzzle = Items.CustomBowWeapon.GetPlayerVisualAnchor(Player)
            + (cursorWorld - Player.MountedCenter).SafeNormalize(new Vector2(Player.direction, 0f)) * 26f;

        if (!TryGetTargetNpc(out NPC? target) || target == null)
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.15f, Volume = 0.55f }, cursorWorld);
                EffectDrawing.SpawnBenedictionClickMiss(bowMuzzle, cursorWorld);
            }
            return;
        }

        // Проверяем попадание белоснежным крестом по любой из 3 вращающихся сфер!
        float hitR = cfg.BellClickRadiusPx;
        float bestDistSq = hitR * hitR;
        int hitBell = -1;

        for (int b = 0; b < 3; b++)
        {
            float dSq = Vector2.DistanceSquared(cursorWorld, _bellWorldPos[b]);
            if (dSq <= bestDistSq)
            {
                bestDistSq = dSq;
                hitBell = b;
            }
        }

        if (hitBell < 0)
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.20f, Volume = 0.52f }, cursorWorld);
                EffectDrawing.SpawnBenedictionClickMiss(bowMuzzle, cursorWorld);
            }
            return;
        }

        BenedictionBellColor note = (BenedictionBellColor)hitBell;
        _bellFlash01[hitBell] = 1.0f;

        // Мелодичный звон колокола + луч света от лука прямо к сфере!
        if (!Main.dedServ)
        {
            float pitch = note switch
            {
                BenedictionBellColor.White => 0.55f,
                BenedictionBellColor.Azure => 0.22f,
                _ => -0.08f
            };
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = pitch, Volume = 0.92f }, _bellWorldPos[hitBell]);
            EffectDrawing.SpawnBenedictionBellChime(bowMuzzle, _bellWorldPos[hitBell], note);
        }

        // Добавляем ноту в буфер и проверяем совпадение с 4 комбинациями!
        if (_sequenceLen < 6)
            _sequence[_sequenceLen++] = note;

        int completedCombo = CheckExactComboMatch();
        if (completedCombo > 0)
        {
            _sequenceLen = 0;
            ExecuteCompletedCombo(completedCombo, target, weaponBaseDamage, knockback, cfg);
            return;
        }

        if (!IsValidPrefixOfAnyCombo())
        {
            // Ошибка в последовательности -> сброс (если последний клик сам валидное начало White/Azure, начинаем с него!)
            _sequenceLen = 0;
            if (note is BenedictionBellColor.White or BenedictionBellColor.Azure)
            {
                _sequence[0] = note;
                _sequenceLen = 1;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.55f, Volume = 0.65f }, Player.Center);
                if (Player.whoAmI == Main.myPlayer)
                    CombatText.NewText(Player.Hitbox, new Color(255, 138, 148), "Chord Broken", dramatic: false);
            }
        }
    }

    private int CheckExactComboMatch()
    {
        for (int c = 0; c < AllCombos.Length; c++)
        {
            BenedictionBellColor[] combo = AllCombos[c];
            if (_sequenceLen != combo.Length)
                continue;

            bool match = true;
            for (int i = 0; i < combo.Length; i++)
            {
                if (_sequence[i] != combo[i]) { match = false; break; }
            }
            if (match)
                return c + 1; // 1 = Attack, 2 = Defense, 3 = Agile, 4 = Faith!
        }
        return 0;
    }

    private bool IsValidPrefixOfAnyCombo()
    {
        for (int c = 0; c < AllCombos.Length; c++)
        {
            BenedictionBellColor[] combo = AllCombos[c];
            if (_sequenceLen > combo.Length)
                continue;

            bool ok = true;
            for (int i = 0; i < _sequenceLen; i++)
            {
                if (_sequence[i] != combo[i]) { ok = false; break; }
            }
            if (ok)
                return true;
        }
        return false;
    }

    private void ExecuteCompletedCombo(int comboId, NPC victim, int weaponBaseDamage, float knockback, BenedictionProfile cfg)
    {
        if (comboId == 1)
        {
            // 1. АТАКУЮЩАЯ (W-W-A-G-W): колоссальный Faith урон по области вокруг жертвы!
            Vector2 epic = victim.Center;
            float r = cfg.AttackComboRadiusPx; // 440px!
            float rSq = r * r;
            int colossalDmg = Math.Max(1, (int)MathF.Round(weaponBaseDamage * cfg.AttackComboDamageMult));

            if (Player.whoAmI == Main.myPlayer)
            {
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC npc = Main.npc[i];
                    if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                        continue;

                    Vector2 closest = Vector2.Clamp(epic, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                    if (Vector2.DistanceSquared(epic, closest) > rSq)
                        continue;

                    int hitDir = npc.Center.X >= epic.X ? 1 : -1;
                    Player.ApplyDamageToNPC(npc, colossalDmg, knockback * 1.8f, hitDir, crit: true, ModContent.GetInstance<FaithDamageClass>());
                }
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.15f, Volume = 1.0f }, epic);
                SoundEngine.PlaySound(SoundID.Item35 with { Pitch = 0.05f, Volume = 1.0f }, epic);
                SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = 0.20f, Volume = 0.90f }, epic);
                EffectDrawing.SpawnBenedictionJudgmentChorus(epic, r);

                if (Player.whoAmI == Main.myPlayer)
                {
                    CombatText.NewText(victim.Hitbox, new Color(255, 242, 168), "JUDGMENT CHORUS!", dramatic: true);
                    WeaponScreenEffectSystem.TriggerImpactFrame(Player, epic, ticks: 3, withDesaturate: false, item: Player.HeldItem, weaponBaseScale: 1.0f);
                    WeaponScreenEffectSystem.TriggerFisheye(Player, epic, -0.42f, 0.92f, 0.15f, Player.HeldItem, 1.0f);
                    WeaponScreenEffectSystem.TriggerPixelSort(Player, epic, 0.72f, -MathHelper.PiOver2, 0.10f, 0.25f, 0.16f, Player.HeldItem, 1.0f);
                    WeaponScreenEffectSystem.AddCameraPunch(Player, epic, Vector2.UnitY, 11.5f, 12f, 11, 1800f, "BeneJudgment", Player.HeldItem, 1.0f);
                }
            }
            return;
        }

        // 2 = Защитная (Aegis), 3 = Проворная (Zephyr), 4 = Веры (Sanctuary) -> игроку И союзникам на 20 сек!
        float allyRSq = cfg.AllyBuffRadiusPx * cfg.AllyBuffRadiusPx;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player other = Main.player[i];
            if (!other.active || other.dead)
                continue;
            bool isAlly = i == Player.whoAmI || other.team == 0 || other.team == Player.team;
            if (!isAlly)
                continue;
            if (i != Player.whoAmI && Vector2.DistanceSquared(Player.Center, other.Center) > allyRSq)
                continue;

            if (other.TryGetModPlayer(out BenedictionPlayer allyBp))
                allyBp.ApplyHymnBuffFromAlly((byte)comboId, cfg.BuffDurationTicks);

            if (!Main.dedServ)
                EffectDrawing.SpawnBenedictionHymnBlessing(other.MountedCenter, (byte)comboId);
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.40f, Volume = 0.96f }, Player.Center);
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = 0.30f, Volume = 0.92f }, Player.Center);
            if (Player.whoAmI == Main.myPlayer)
            {
                (string label, Color col) = comboId switch
                {
                    2 => ("AEGIS HYMN! (+15% DR • +40% DEF)", new Color(128, 224, 255)),
                    3 => ("ZEPHYR ANTHEM! (+25% SPD • +40% FLIGHT)", new Color(248, 252, 255)),
                    _ => ("SANCTUARY LITANY! (+6 HP/s • +12 MP/s)", new Color(255, 228, 128))
                };
                CombatText.NewText(Player.Hitbox, col, label, dramatic: true);
                WeaponScreenEffectSystem.AddCameraPunch(Player, Player.Center, Vector2.Zero, 5.2f, 10f, 7, 1100f, "BeneHymn", Player.HeldItem, 0.96f);
            }
        }
    }

    private void UpdateOrbitingTargetAndSpheres(BenedictionProfile cfg)
    {
        if (!IsHoldingBenediction)
        {
            _targetNpcIndex = -1;
            _hoveredBell = -1;
            return;
        }

        // Выбираем цель: приоритет живому боссу на экране, иначе враг ближе к курсору в пределах экрана!
        Rectangle viewRect = new(
            (int)Main.screenPosition.X - 96,
            (int)Main.screenPosition.Y - 96,
            Main.screenWidth + 192,
            Main.screenHeight + 192
        );

        bool keepCurrent = false;
        if (TryGetTargetNpc(out NPC? cur) && cur != null && viewRect.Intersects(cur.Hitbox))
            keepCurrent = true;

        if (!keepCurrent)
        {
            int bestIdx = -1;
            float bestScore = float.MaxValue;
            Vector2 cursor = Main.MouseWorld;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0)
                    continue;
                if (NPCID.Sets.CountsAsCritter[n.type])
                    continue;
                if (!viewRect.Intersects(n.Hitbox))
                    continue;

                float d = Vector2.Distance(cursor, n.Center);
                float score = n.boss ? d * 0.25f : d;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }
            _targetNpcIndex = bestIdx;
        }

        if (!TryGetTargetNpc(out NPC? host) || host == null)
        {
            _hoveredBell = -1;
            return;
        }

        // Вращаем 3 ангельские сферы с высокой скоростью (если не заморожены ПКМ на 8с!)
        if (_freezeTicks > 0)
            _freezeTicks--;
        else
            _orbitAngle = MathHelper.WrapAngle(_orbitAngle + cfg.BellOrbitRadPerTick);

        // Орбита прямо внутри/по контуру коллизии врага (с небольшим красивым 3D-наклоном)
        float rx = Math.Clamp(host.width * 0.48f + 24f, 44f, 152f);
        float ry = Math.Clamp(host.height * 0.48f + 24f, 44f, 152f);

        _hoveredBell = -1;
        float bestHoverSq = cfg.BellClickRadiusPx * cfg.BellClickRadiusPx;
        Vector2 mouseW = Main.MouseWorld;

        for (int b = 0; b < 3; b++)
        {
            if (_bellFlash01[b] > 0f)
                _bellFlash01[b] = MathF.Max(0f, _bellFlash01[b] - 0.08f);

            float a = _orbitAngle + b * (MathHelper.TwoPi / 3f);
            Vector2 off = new(MathF.Cos(a) * rx, MathF.Sin(a) * ry);
            _bellWorldPos[b] = host.Center + off;

            if (Player.whoAmI == Main.myPlayer)
            {
                float dSq = Vector2.DistanceSquared(mouseW, _bellWorldPos[b]);
                if (dSq <= bestHoverSq)
                {
                    bestHoverSq = dSq;
                    _hoveredBell = b;
                }
            }
        }
    }

    public override void ResetEffects()
    {
        if (_defenseHymnTicks > 0) _defenseHymnTicks--;
        if (_agileHymnTicks > 0) _agileHymnTicks--;
        if (_faithHymnTicks > 0) _faithHymnTicks--;
        if (_dashExtendTicks > 0) _dashExtendTicks--;
    }

    public override void PostUpdateEquips()
    {
        BenedictionProfile cfg = GetConfig();

        // 2. ЗАЩИТНАЯ КОМБИНАЦИЯ (+15% DR, +40% брони)
        if (_defenseHymnTicks > 0)
        {
            Player.endurance += cfg.DefenseDrBonus;
            Player.statDefense *= cfg.DefenseArmorMult;
        }

        // 3. ПРОВОРНАЯ КОМБИНАЦИЯ (+15% скорострельности, +40% flight time, улучшенный рывок и -15% КД рывка!)
        if (_agileHymnTicks > 0)
        {
            Player.GetAttackSpeed(DamageClass.Generic) += cfg.AgileAttackSpeedBonus;
            if (Player.wingTimeMax > 0)
                Player.wingTimeMax = (int)MathF.Round(Player.wingTimeMax * (1f + cfg.AgileFlightTimeBonus));

            // Усиление рывка: быстрее, дальше и -15% к КД рывка!
            bool dashingNow = Player.dashDelay < 0 || Player.eocDash > 0;
            if (dashingNow && !_wasDashing)
            {
                Player.velocity.X *= cfg.AgileDashSpeedMult;
                if (MathF.Abs(Player.velocity.Y) > 1.5f)
                    Player.velocity.Y *= 1.14f;
                _dashExtendTicks = 4;
            }
            else if (_dashExtendTicks > 0 && dashingNow)
            {
                Player.velocity.X *= 1.035f;
            }

            // Когда КД рывка только стартовал (> 0) — режем его на 15%!
            if (Player.dashDelay > 0 && _prevDashDelay <= 0)
                Player.dashDelay = Math.Max(1, (int)MathF.Round(Player.dashDelay * (1f - cfg.AgileDashCooldownReduction)));

            _wasDashing = dashingNow;
            _prevDashDelay = Player.dashDelay;
        }
        else
        {
            _wasDashing = false;
            _prevDashDelay = Player.dashDelay;
        }

        // 4. КОМБИНАЦИЯ ВЕРЫ (+10% быстрее восстановление банок HP)
        if (_faithHymnTicks > 0)
        {
            Player.potionDelayTime = Math.Max(60, (int)MathF.Round(Player.potionDelayTime * (1f - cfg.FaithPotionSicknessSpeedup)));
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        if (_agileHymnTicks <= 0)
            return;

        BenedictionProfile cfg = GetConfig();
        float bonus = cfg.AgileMoveSpeedBonus; // +25% скорости бега!
        Player.moveSpeed += bonus;
        Player.maxRunSpeed *= 1f + bonus;
        Player.runAcceleration *= 1f + bonus;
    }

    public override void UpdateLifeRegen()
    {
        if (_faithHymnTicks > 0)
        {
            BenedictionProfile cfg = GetConfig();
            Player.lifeRegen += cfg.FaithHpRegenPerSec * 2; // 6 HP/сек = +12 lifeRegen!
        }
    }

    public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
    {
        if (_faithHymnTicks > 0 && healValue > 0)
            healValue = Math.Max(1, (int)MathF.Round(healValue * (1f + GetConfig().FaithPotionBonus)));
    }

    public override void GetHealMana(Item item, bool quickHeal, ref int healValue)
    {
        if (_faithHymnTicks > 0 && healValue > 0)
            healValue = Math.Max(1, (int)MathF.Round(healValue * (1f + GetConfig().FaithPotionBonus)));
    }

    public override void PostUpdate()
    {
        BenedictionProfile cfg = GetConfig();
        UpdateOrbitingTargetAndSpheres(cfg);

        // 4. Комбинация Веры: гарантированные +12 маны/сек (1 MP каждые 5 тиков!) и ускорение текущего Potion Sickness на 10%!
        if (_faithHymnTicks > 0)
        {
            _faithManaTickAccum++;
            if (_faithManaTickAccum >= 5)
            {
                _faithManaTickAccum = 0;
                if (Player.statMana < Player.statManaMax2)
                    Player.statMana = Math.Min(Player.statManaMax2, Player.statMana + 1);
            }

            _faithSicknessTickAccum++;
            if (_faithSicknessTickAccum >= 10)
            {
                _faithSicknessTickAccum = 0;
                int idx = Player.FindBuffIndex(BuffID.PotionSickness);
                if (idx >= 0 && Player.buffTime[idx] > 2)
                    Player.buffTime[idx]--;
            }
        }
        else
        {
            _faithManaTickAccum = 0;
            _faithSicknessTickAccum = 0;
        }
    }

    public override void UpdateDead()
    {
        _sequenceLen = 0;
        _targetNpcIndex = -1;
        _freezeTicks = 0;
        _defenseHymnTicks = 0;
        _agileHymnTicks = 0;
        _faithHymnTicks = 0;
    }

    public override void OnEnterWorld()
    {
        _sequenceLen = 0;
        _targetNpcIndex = -1;
        _freezeTicks = 0;
        _defenseHymnTicks = 0;
        _agileHymnTicks = 0;
        _faithHymnTicks = 0;
    }
}
