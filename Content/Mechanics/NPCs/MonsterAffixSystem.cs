using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using helluvia01.Content.Configs;
using helluvia01.Content.Mechanics.Tower.Runtime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
namespace helluvia01.Content.Mechanics.Affixes;

public abstract class MonsterAffix : ModType, ILocalizedModType
{
    public int Type { get; internal set; }
    public string LocalizationCategory => "MonsterAffixes";

    public LocalizedText PrefixName { get; private set; }

    /// Закэшированная текстура иконки аффикса (может быть null, если PNG не найден).
    public Asset<Texture2D> IconAsset { get; private set; }

    /// Вес шанса выпадения. Обычные = 100, редкие = 40, ультимативные = 5.
    public virtual int Weight => 100;

    /// Если true — аффикс считается ультимативным и занимает оба слота сразу.
    public virtual bool IsUltimate => false;

    /// Путь к текстуре. По умолчанию: ИмяМода/Assets/Affixes/ИмяКласса
    /// Можно переопределить в конкретном аффиксе при необходимости.
    public virtual string Texture => $"{Mod.Name}/Content/Assets/AffixesIcon/{Name}";

    public virtual Color? TintColor => null;

    public virtual MonsterAffix NewInstance() => (MonsterAffix)MemberwiseClone();

    protected sealed override void Register()
    {
        ModTypeLookup<MonsterAffix>.Register(this);
        Type = AffixLoader.Register(this);
        PrefixName = this.GetLocalization(nameof(PrefixName), () => Name);

        // Загружаем текстуру только на клиенте (на выделенном сервере графики нет)
      
    }

    public sealed override void SetupContent() => SetStaticDefaults();

    public override void SetStaticDefaults()
    {
        // Загружаем текстуру только на клиенте (на выделенном сервере графики нет)
        if (!Main.dedServ && ModContent.RequestIfExists<Texture2D>(Texture, out var asset))
        {
            IconAsset = asset;
        }
    }

    public string GetDisplayName()
    {
        string val = PrefixName?.Value;
        return string.IsNullOrWhiteSpace(val) ? Name : val;
    }

    public virtual void OnSpawn(NPC npc) { }
    public virtual void AI(NPC npc) { }
    public virtual void OnKill(NPC npc) { }
    public virtual void OnPlayerHit(NPC npc, Player target, Player.HurtInfo hurtInfo) { }
    public virtual void OnHitByAnything(NPC npc, Player attacker, NPC.HitInfo hit, int damageDone) { }
    public virtual void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) { }
}
// ============================================================================
// 2. ЗАГРУЗЧИК И РЕЕСТР АФФИКСОВ
// ============================================================================
public class AffixLoader : ILoadable
{
    private static readonly List<MonsterAffix> _affixes = new();

    public static int Count => _affixes.Count;

    internal static int Register(MonsterAffix affix)
    {
        int id = _affixes.Count;
        _affixes.Add(affix);
        return id;
    }

    public static MonsterAffix Get(int type)
    {
        return type >= 0 && type < _affixes.Count ? _affixes[type] : null;
    }

    public void Load(Mod mod) { }

    public void Unload()
    {
        _affixes.Clear();
    }
}


// ============================================================================
// 4. ГЛОБАЛЬНЫЙ ОБРАБОТЧИК НА NPC (Синхронизация и вызов хуков)
// ============================================================================
public class AffixSystem : GlobalNPC
{
    private string _cachedAffixHeader;
    public override bool InstancePerEntity => true;

    private readonly List<MonsterAffix> _affixes = new();
    private bool _syncedFromServer;

    public IReadOnlyList<MonsterAffix> ActiveAffixes => _affixes;

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (AffixLoader.Count == 0 || !CanHaveAffixes(npc, source))
            return;

        var serverConfig = AffixServerConfig.Instance;

        if (source is TowerEnemySource tower)
        {
            if (serverConfig.AffixSpawnChancePercent <= 0)
                return;

            int count = tower.AffixCount(Main.rand.NextFloat());
            if (count == 0)
                return;

            MonsterAffix primary = PickWeightedAffix(null, allowUltimate: false);
            if (primary == null)
                return;
            AddAffixByType(npc, primary.Type);
            if (count == 2 && serverConfig.SecondAffixChancePercent > 0)
            {
                MonsterAffix secondary = PickWeightedAffix(primary, allowUltimate: false);
                if (secondary != null)
                    AddAffixByType(npc, secondary.Type);
            }
            npc.netUpdate = true;
            return;
        }

        // 1. Общий шанс спавна моба с аффиксами (по умолчанию 20%)
        if (serverConfig.AffixSpawnChancePercent <= 0 || Main.rand.Next(100) >= serverConfig.AffixSpawnChancePercent)
            return;

        MonsterAffix first = null;

        // 2. Отдельный фиксированный ролл на ультимативного мини-босса (по умолчанию 2% от аффиксных мобов)
        bool canRollUltimate = Main.hardMode || serverConfig.AllowInPreHardmodeUltimate;
        if (canRollUltimate && serverConfig.UltimateAffixChancePercent > 0f &&
            Main.rand.NextFloat(100f) < serverConfig.UltimateAffixChancePercent)
        {
            first = PickWeightedAffix(exclude: null, allowUltimate: true, onlyUltimate: true);
        }

        // Если ультимативный не выпал (или отключён) — тянем обычный аффикс
        first ??= PickWeightedAffix(exclude: null, allowUltimate: false, onlyUltimate: false);
        if (first == null)
            return;

        AddAffixByType(npc, first.Type);

        // 3. Шанс на второй обычный аффикс (по умолчанию 25%)
        if (!first.IsUltimate && AffixLoader.Count > 1 && Main.rand.Next(100) < serverConfig.SecondAffixChancePercent)
        {
            MonsterAffix second = PickWeightedAffix(exclude: first, allowUltimate: false, onlyUltimate: false);
            if (second != null)
            {
                AddAffixByType(npc, second.Type);
            }
        }

        // 4. Оповещение в чат при спавне ультимативного мини-босса
        if (first.IsUltimate && serverConfig.AnnounceUltimateSpawn)
        {
            Color alertColor = first.TintColor ?? new Color(255, 110, 60);
            string msg = $"{first.GetDisplayName()} {npc.TypeName} пробудился поблизости!";

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                Main.NewText(msg, alertColor);
            }
            else if (Main.netMode == NetmodeID.Server)
            {
                Terraria.Chat.ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(msg), alertColor);
            }
        }

        npc.netUpdate = true;
    }

    private static MonsterAffix PickWeightedAffix(MonsterAffix exclude, bool allowUltimate = true, bool onlyUltimate = false)
    {
        int totalWeight = 0;
        for (int i = 0; i < AffixLoader.Count; i++)
        {
            MonsterAffix a = AffixLoader.Get(i);
            if (a == null || a == exclude)
                continue;
            if (onlyUltimate && !a.IsUltimate)
                continue;
            if (!allowUltimate && a.IsUltimate)
                continue;

            totalWeight += Math.Max(1, a.Weight);
        }

        if (totalWeight <= 0)
            return null;

        int roll = Main.rand.Next(totalWeight);
        for (int i = 0; i < AffixLoader.Count; i++)
        {
            MonsterAffix a = AffixLoader.Get(i);
            if (a == null || a == exclude)
                continue;
            if (onlyUltimate && !a.IsUltimate)
                continue;
            if (!allowUltimate && a.IsUltimate)
                continue;

            roll -= Math.Max(1, a.Weight);
            if (roll < 0)
                return a;
        }

        return null;
    }

    private static bool CanHaveAffixes(NPC npc, IEntitySource source)
    {
        // 1. Базовые исключения
        if (npc.friendly || npc.boss || npc.CountsAsACritter || npc.lifeMax <= 5)
            return false;

        // 2. Защита от сегментов червей и многосоставных боссов (DoG, Storm Weaver и др.)
        if (npc.realLife != -1)
            return false;

        // 3. Защита от невидимых технических NPC-триггеров и бессмертных объектов
        if (npc.immortal || npc.dontTakeDamage || !npc.chaseable)
            return false;

        // 4. Защита от бесконечного деления (если моб заспавнен другим мобом)
        if (source is EntitySource_Parent parentSource && parentSource.Entity is NPC)
            return false;

        return true;
    }

    public void AddAffixByType(NPC npc, int type)
    {
        MonsterAffix template = AffixLoader.Get(type);
        if (template == null)
            return;

        MonsterAffix instance = template.NewInstance();
        _affixes.Add(instance);
        instance.OnSpawn(npc);
    }

    // Вызывай этот метод в конце AddAffixByType (после добавления в _affixes)
    private void RebuildAffixHeader()
    {
        if (_affixes == null || _affixes.Count == 0)
        {
            _cachedAffixHeader = null;
            return;
        }

        // Используем GetDisplayName() вместо прямого PrefixName.Value
        var names = new List<string>(_affixes.Count);
        for (int i = 0; i < _affixes.Count; i++)
        {
            if (_affixes[i] != null)
                names.Add(_affixes[i].GetDisplayName());
        }

        _cachedAffixHeader = names.Count > 0 ? string.Join(" • ", names) : null;
    }

    

    public override void ModifyTypeName(NPC npc, ref string typeName)
    {
        if (!AffixClientConfig.Instance.ShowPrefixesInHoverName)
            return;

        if (_affixes == null || _affixes.Count == 0)
            return;

        for (int i = 0; i < _affixes.Count; i++)
        {
            MonsterAffix affix = _affixes[i];
            if (affix != null)
            {
                typeName = $"{affix.GetDisplayName()} {typeName}";
            }
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || _affixes == null || _affixes.Count == 0 || npc.alpha >= 250)
            return;

        var config = AffixClientConfig.Instance;
        if (config.DisplayMode == AffixDisplayMode.Disabled)
            return;

        bool isHoveredOrDamaged = npc.Hitbox.Contains(Main.MouseWorld.ToPoint()) || npc.life < npc.lifeMax;

        bool showIcons = config.DisplayMode is AffixDisplayMode.IconsAndText
            or AffixDisplayMode.IconsOnly
            or AffixDisplayMode.IconsAlwaysTextHover;

        bool showText = config.DisplayMode switch
        {
            AffixDisplayMode.IconsAndText => true,
            AffixDisplayMode.TextOnly => true,
            AffixDisplayMode.IconsAlwaysTextHover => isHoveredOrDamaged,
            _ => false
        };

        float iconScale = config.IconScale;
        const int spacing = 3;

        Vector2 anchorWorld = new Vector2(npc.Center.X, npc.Top.Y + npc.gfxOffY - config.VerticalOffset);
        float currentBottomY = anchorWorld.Y - screenPos.Y;

        // 1. Отрисовка PNG-иконок
        if (showIcons)
        {
            float iconsTotalWidth = 0f;
            float iconsMaxHeight = 0f;
            int validIcons = 0;

            for (int i = 0; i < _affixes.Count; i++)
            {
                var asset = _affixes[i]?.IconAsset;
                if (asset is not { IsLoaded: true })
                    continue;

                Texture2D tex = asset.Value;
                iconsTotalWidth += tex.Width * iconScale + (validIcons > 0 ? spacing : 0);
                if (tex.Height * iconScale > iconsMaxHeight)
                    iconsMaxHeight = tex.Height * iconScale;
                validIcons++;
            }

            if (validIcons > 0)
            {
                float startX = anchorWorld.X - screenPos.X - iconsTotalWidth * 0.5f;
                float iconTopY = currentBottomY - iconsMaxHeight;

                if (config.DrawIconBackground && TextureAssets.MagicPixel.IsLoaded)
                {
                    Rectangle bgRect = new Rectangle(
                        (int)(startX - 2),
                        (int)(iconTopY - 2),
                        (int)(iconsTotalWidth + 4),
                        (int)(iconsMaxHeight + 4)
                    );
                    spriteBatch.Draw(TextureAssets.MagicPixel.Value, bgRect, Color.Black * 0.55f);
                }

                float curX = startX;
                for (int i = 0; i < _affixes.Count; i++)
                {
                    var asset = _affixes[i]?.IconAsset;
                    if (asset is not { IsLoaded: true })
                        continue;

                    Texture2D tex = asset.Value;
                    float offsetY = (iconsMaxHeight - tex.Height * iconScale) * 0.5f;
                    spriteBatch.Draw(tex, new Vector2(curX, iconTopY + offsetY), null, Color.White, 0f, Vector2.Zero, iconScale, SpriteEffects.None, 0f);
                    curX += tex.Width * iconScale + spacing;
                }

                currentBottomY = iconTopY - 4f;
            }
            for (int i = 0; i < _affixes.Count; i++)
            {
                _affixes[i]?.PostDraw(npc, spriteBatch, screenPos, drawColor);
            }
        }

        // 2. Отрисовка текста над иконками
        if (showText && !string.IsNullOrEmpty(_cachedAffixHeader) && FontAssets.MouseText.IsLoaded)
        {
            string header = _cachedAffixHeader;
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            float textScale = config.TextScale;

            Vector2 textSize = font.MeasureString(header) * textScale;
            Vector2 textPos = new Vector2(anchorWorld.X - screenPos.X - textSize.X * 0.5f, currentBottomY - textSize.Y);

            Color baseColor = _affixes[0]?.TintColor ?? new Color(255, 220, 100);
            Color textColor = Color.Lerp(baseColor, Color.White, 0.4f);

            Utils.DrawBorderStringFourWay(
                spriteBatch,
                font,
                header,
                textPos.X,
                textPos.Y,
                textColor,
                Color.Black,
                Vector2.Zero,
                textScale
            );
        }
    }

    // --- СЕТЕВАЯ СИНХРОНИЗАЦИЯ ---

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        bool hasAffixes = _affixes.Count > 0;
        bitWriter.WriteBit(hasAffixes);

        if (!hasAffixes)
            return;

        binaryWriter.Write((byte)_affixes.Count);
        foreach (var affix in _affixes)
        {
            binaryWriter.Write((byte)affix.Type);
        }
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        if (!bitReader.ReadBit())
            return;

        byte count = binaryReader.ReadByte();

        // Если моб уже получил аффиксы при спавне — просто вычитываем байты из потока
        if (_syncedFromServer)
        {
            for (int i = 0; i < count; i++)
                binaryReader.ReadByte();
            return;
        }

        _affixes.Clear();
        for (int i = 0; i < count; i++)
        {
            byte type = binaryReader.ReadByte();
            AddAffixByType(npc, type);
        }

        _syncedFromServer = true;
    }

    // --- ПРОБРОС ХУКОВ В АКТИВНЫЕ АФФИКСЫ ---
    public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        for (int i = 0; i < _affixes.Count; i++)
            _affixes[i].OnHitByAnything(npc, player, hit, damageDone);
    }

    public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        if (projectile.friendly && projectile.owner >= 0 && projectile.owner < Main.maxPlayers)
        {
            Player owner = Main.player[projectile.owner];
            if (owner.active)
            {
                for (int i = 0; i < _affixes.Count; i++)
                    _affixes[i].OnHitByAnything(npc, owner, hit, damageDone);
            }
        }
    }

    public override void AI(NPC npc)
    {
        for (int i = 0; i < _affixes.Count; i++)
            _affixes[i].AI(npc);
    }

    public override void OnKill(NPC npc)
    {
        for (int i = 0; i < _affixes.Count; i++)
            _affixes[i].OnKill(npc);
    }

    public override void OnHitPlayer(NPC npc, Player target, Player.HurtInfo hurtInfo)
    {
        for (int i = 0; i < _affixes.Count; i++)
            _affixes[i].OnPlayerHit(npc, target, hurtInfo);
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        for (int i = 0; i < _affixes.Count; i++)
        {
            if (_affixes[i].TintColor.HasValue)
            {
                drawColor = drawColor.MultiplyRGB(_affixes[i].TintColor.Value);
            }
        }
    }
}
