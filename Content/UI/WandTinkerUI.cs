using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Items;

namespace helluvia01.Content.Mechanics.TinkerWands.UI
{
    public class WandSpellSlotElement : UIElement
    {
        private readonly WandTinkerState _parentState;
        private readonly int _slotIndex;

        public WandSpellSlotElement(WandTinkerState parentState, int slotIndex)
        {
            _parentState = parentState;
            _slotIndex = slotIndex;
            Width.Set(46f, 0f);
            Height.Set(46f, 0f);
        }

        public override void LeftClick(UIMouseEvent evt)
        {
            NoitaWandBase wand = _parentState.ActiveWand;
            if (wand == null || _slotIndex >= wand.SpellSlots.Length)
                return;

            Item slotItem = wand.SpellSlots[_slotIndex];

            // Shift + Click: быстро вернуть заклинание в инвентарь
            if (Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftShift) && !slotItem.IsAir)
            {
                Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_Misc("WandTinkerEject"), slotItem.Clone(), slotItem.stack);
                slotItem.TurnToAir();
                wand.RebuildEngine();
                SoundEngine.PlaySound(SoundID.Grab);
                return;
            }

            // Берем заклинание из слота пустой рукой
            if (Main.mouseItem.IsAir)
            {
                if (!slotItem.IsAir)
                {
                    Main.mouseItem = slotItem.Clone();
                    slotItem.TurnToAir();
                    wand.RebuildEngine();
                    SoundEngine.PlaySound(SoundID.Grab);
                }
                return;
            }

            // Разрешаем класть в слоты палочки ТОЛЬКО заклинания NoitaSpellItem
            if (Main.mouseItem.ModItem is not NoitaSpellItem)
                return;

            if (slotItem.IsAir)
            {
                // Кладем ровно 1 штуку из стака в пустой слот
                Item single = Main.mouseItem.Clone();
                single.stack = 1;
                wand.SpellSlots[_slotIndex] = single;

                Main.mouseItem.stack--;
                if (Main.mouseItem.stack <= 0)
                    Main.mouseItem.TurnToAir();

                wand.RebuildEngine();
                SoundEngine.PlaySound(SoundID.Grab);
            }
            else if (Main.mouseItem.stack == 1)
            {
                // Меняем местами (Swap) — удобно переставлять очередность спеллов!
                (wand.SpellSlots[_slotIndex], Main.mouseItem) = (Main.mouseItem, wand.SpellSlots[_slotIndex]);
                wand.RebuildEngine();
                SoundEngine.PlaySound(SoundID.Grab);
            }
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            NoitaWandBase wand = _parentState.ActiveWand;
            if (wand == null || _slotIndex >= wand.SpellSlots.Length)
                return;

            CalculatedStyle dims = GetDimensions();
            Rectangle rect = dims.ToRectangle();

            if (IsMouseHovering)
                Main.LocalPlayer.mouseInterface = true;

            Item item = wand.SpellSlots[_slotIndex];
            SpellDefinition def = !item.IsAir && item.ModItem is NoitaSpellItem si ? si.Definition : null;

            // Цвет рамки по категории заклинания (как в Noita)
            Color borderColor = def?.Category switch
            {
                SpellCategory.Projectile => new Color(175, 115, 255),
                SpellCategory.Modifier => new Color(85, 210, 255),
                SpellCategory.Multicast => new Color(255, 220, 100),
                SpellCategory.Meta => new Color(255, 110, 130),
                _ => IsMouseHovering ? new Color(150, 150, 180) : new Color(75, 65, 95)
            };

            Color bgColor = IsMouseHovering ? new Color(34, 28, 48, 235) : new Color(20, 16, 30, 220);

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            spriteBatch.Draw(pixel, rect, bgColor);

            // Рамка 2px
            spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, 2), borderColor);
            spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - 2, rect.Width, 2), borderColor);
            spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, 2, rect.Height), borderColor);
            spriteBatch.Draw(pixel, new Rectangle(rect.Right - 2, rect.Y, 2, rect.Height), borderColor);

            // Номер очередности в верхнем левом углу
            Utils.DrawBorderString(spriteBatch, (_slotIndex + 1).ToString(), new Vector2(rect.X + 4, rect.Y + 2), new Color(165, 165, 190), 0.65f);

            if (!item.IsAir)
            {
                Main.instance.LoadItem(item.type);
                Main.GetItemDrawFrame(item.type, out Texture2D tex, out Rectangle frame);
                Color tint = def?.AccentColor ?? Color.White;

                float scale = 1f;
                int maxDim = System.Math.Max(frame.Width, frame.Height);
                if (maxDim > 28)
                    scale = 28f / maxDim;

                Vector2 center = rect.Center.ToVector2() + new Vector2(0f, -5f);
                spriteBatch.Draw(tex, center, frame, Color.White, 0f, frame.Size() * 0.5f, scale, SpriteEffects.None, 0f);

                // Короткий код спелла снизу, чтобы мгновенно читать цепочку глазами
                if (def != null)
                    Utils.DrawBorderString(spriteBatch, def.ShortCode, new Vector2(rect.X + 3, rect.Bottom - 14), tint, 0.55f);

                if (IsMouseHovering)
                {
                    Main.HoverItem = item.Clone();
                    Main.hoverItemName = item.Name;
                }
            }
        }
    }

    public class WandTinkerState : UIState
    {
        public NoitaWandBase ActiveWand { get; private set; }

        private UIPanel _panel;
        private readonly List<WandSpellSlotElement> _slotElements = new();
        private Rectangle _shuffleButtonRect;
        private Rectangle _closeButtonRect;

        public override void OnInitialize()
        {
            _panel = new UIPanel();
            _panel.Left.Set(75f, 0f);
            _panel.Top.Set(280f, 0f);
            _panel.Width.Set(530f, 0f);
            _panel.Height.Set(158f, 0f);
            _panel.BackgroundColor = new Color(18, 14, 28, 235);
            _panel.BorderColor = new Color(135, 85, 195);
            Append(_panel);
        }

        public void BindWand(NoitaWandBase wand)
        {
            ActiveWand = wand;
            foreach (var slot in _slotElements)
                _panel.RemoveChild(slot);
            _slotElements.Clear();

            if (wand == null)
                return;

            wand.EnsureInitialized();
            int cap = wand.SpellSlots.Length;

            // До 13 слотов — 1 ряд, от 14 до 26 слотов — автоматически 2 ряда (готово под 26-слотовые God Wands)
            const int maxSlotsPerRow = 13;
            int cols = System.Math.Min(cap, maxSlotsPerRow);
            int rows = (cap + maxSlotsPerRow - 1) / maxSlotsPerRow;

            float panelWidth = System.Math.Max(520f, 24f + cols * 50f);
            float panelHeight = 108f + rows * 50f;
            _panel.Width.Set(panelWidth, 0f);
            _panel.Height.Set(panelHeight, 0f);

            for (int i = 0; i < cap; i++)
            {
                int col = i % maxSlotsPerRow;
                int row = i / maxSlotsPerRow;

                var slot = new WandSpellSlotElement(this, i);
                slot.Left.Set(4f + col * 50f, 0f);
                slot.Top.Set(68f + row * 50f, 0f);
                _panel.Append(slot);
                _slotElements.Add(slot);
            }

            Recalculate();
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (ActiveWand == null)
                return;

            if (_panel.IsMouseHovering)
                Main.LocalPlayer.mouseInterface = true;

            // Закрываем UI, если игрок закрыл инвентарь
            if (!Main.playerInventory)
            {
                WandTinkerUISystem.Close();
                return;
            }

            // Обработка клика по кнопкам Shuffle и [X]
            if (Main.mouseLeft && Main.mouseLeftRelease)
            {
                Point mouse = new Point(Main.mouseX, Main.mouseY);
                if (_shuffleButtonRect.Contains(mouse))
                {
                    if (ActiveWand.AllowShuffleToggle)
                    {
                        ActiveWand.ShuffleOverride = !ActiveWand.ShuffleOverride;
                        ActiveWand.RebuildEngine();
                        SoundEngine.PlaySound(SoundID.MenuTick);
                    }
                    else
                    {
                        SoundEngine.PlaySound(SoundID.Unlock with { Pitch = -0.6f, Volume = 0.5f });
                    }
                }
            }
        }

        public override void Draw(SpriteBatch spriteBatch)
        {
            base.Draw(spriteBatch);

            if (ActiveWand == null)
                return;

            CalculatedStyle dims = _panel.GetDimensions();
            Vector2 topLeft = new Vector2(dims.X + 14f, dims.Y + 10f);
            var stats = ActiveWand.Engine.Stats;

            _panel.BorderColor = ActiveWand.WandAccentColor;

            Utils.DrawBorderString(spriteBatch, stats.Name, topLeft, ActiveWand.WandAccentColor, 0.95f);

            string meta = $"Cast: {stats.BaseCastDelayTicks / 60f:0.00}s  |  Rech: {stats.BaseRechargeTicks / 60f:0.00}s  |  Spells/Cast: {stats.SpellsPerCast}  |  Mana: {(int)ActiveWand.Engine.CurrentMana}/{(int)stats.ManaMax} (+{(int)stats.ManaChargePerSecond}/s)";
            Utils.DrawBorderString(spriteBatch, meta, topLeft + new Vector2(0f, 22f), new Color(180, 215, 255), 0.68f);

            string acLine = stats.AlwaysCast != SpellId.None
                ? $"Always Cast: {SpellRegistry.Get(stats.AlwaysCast)?.DisplayName ?? stats.AlwaysCast.ToString()}"
                : "Always Cast: None";
            Color acColor = stats.AlwaysCast != SpellId.None ? new Color(115, 255, 165) : new Color(115, 115, 135);
            Utils.DrawBorderString(spriteBatch, acLine, topLeft + new Vector2(0f, 40f), acColor, 0.68f);

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            _shuffleButtonRect = new Rectangle((int)(dims.X + dims.Width - 165f), (int)(dims.Y + 8f), 120, 22);
            Color shufBg = ActiveWand.ShuffleOverride
                ? (ActiveWand.AllowShuffleToggle ? new Color(135, 45, 65, 230) : new Color(95, 35, 45, 200))
                : (ActiveWand.AllowShuffleToggle ? new Color(40, 85, 75, 230) : new Color(35, 55, 60, 200));

            spriteBatch.Draw(pixel, _shuffleButtonRect, shufBg);
            string shufLabel = ActiveWand.ShuffleOverride ? "Shuffle: ON" : "Shuffle: OFF";
            if (!ActiveWand.AllowShuffleToggle)
                shufLabel += " [L]";
            Utils.DrawBorderString(spriteBatch, shufLabel, new Vector2(_shuffleButtonRect.X + 7, _shuffleButtonRect.Y + 3), Color.White, 0.65f);

            _closeButtonRect = new Rectangle((int)(dims.X + dims.Width - 36f), (int)(dims.Y + 8f), 24, 22);
            spriteBatch.Draw(pixel, _closeButtonRect, new Color(90, 35, 45, 230));
            Utils.DrawBorderString(spriteBatch, "X", new Vector2(_closeButtonRect.X + 7, _closeButtonRect.Y + 2), Color.White, 0.75f);

            Utils.DrawBorderString(spriteBatch, "LMB: Place / Swap Spell   |   Shift+LMB: Eject   |   Order runs Left → Right",
                new Vector2(dims.X + 14f, dims.Y + dims.Height - 22f), new Color(145, 145, 165), 0.65f);
        }
    }


    

    public class WandTinkerUISystem : ModSystem
    {
        private static UserInterface _userInterface;
        private static WandTinkerState _state;

        public override void Load()
        {
            if (Main.dedServ)
                return;

            _userInterface = new UserInterface();
            _state = new WandTinkerState();
            _state.Activate();
        }

        public override void Unload()
        {
            _userInterface = null;
            _state = null;
        }


        public static void Close()
        {
            _state?.BindWand(null);
            _userInterface?.SetState(null);
        }

        public override void UpdateUI(GameTime gameTime)
        {
            if (_userInterface?.CurrentState != null)
                _userInterface.Update(gameTime);
        }
        private static uint _lastToggleTick;

        public static void ToggleForWand(NoitaWandBase wand)
        {
            if (Main.dedServ)
                return;

            if (Main.GameUpdateCount - _lastToggleTick < 6)
                return;
            _lastToggleTick = Main.GameUpdateCount;

            if (_userInterface == null || _state == null)
            {
                _userInterface = new UserInterface();
                _state = new WandTinkerState();
                _state.Activate();
            }

            if (_userInterface.CurrentState == _state && _state.ActiveWand == wand)
            {
                Close();
                return;
            }

            Main.playerInventory = true;
            _state.BindWand(wand);
            _userInterface.SetState(_state);
            SoundEngine.PlaySound(SoundID.MenuOpen);
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int invIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Inventory"));
            if (invIndex != -1)
            {
                layers.Insert(invIndex + 1, new LegacyGameInterfaceLayer(   
                    "Helluvia01: WandTinkerUI",
                    () =>
                    {
                        if (_userInterface?.CurrentState != null)
                            _userInterface.Draw(Main.spriteBatch, new GameTime());
                        return true;
                    },
                    InterfaceScaleType.UI
                ));
            }
        }
    }
    
}
