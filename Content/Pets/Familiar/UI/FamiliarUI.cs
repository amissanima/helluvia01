using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.Audio;
using ReLogic.Graphics;

namespace helluvia01.Content.Pets.Familiar;

public sealed class FamiliarUI : ModSystem
{
    private UserInterface ui;
    private JournalState journal;
    private ChestState chest;
    private GameTime lastTime;
    public override void Load()
    {
        if(Main.dedServ)return;
        ui=new UserInterface();journal=new JournalState();chest=new ChestState();
        journal.Activate();chest.Activate();
    }
    public override void Unload()
    {
        if(!Main.dedServ)FamiliarVisuals.Clear();
        ui=null;journal=null;chest=null;
    }
    public override void UpdateUI(GameTime gameTime)
    {
        lastTime=gameTime;if(ui==null)return;
        var player=Main.LocalPlayer;var data=player.GetModPlayer<FamiliarPlayer>();
        // UI updates also run when gameplay is paused with the inventory open.
        // Shared keyboard latches prevent a second dispatch in ProcessTriggers.
        data.PollKeyboard();
        if(!Main.playerInventory || player.chest!=-1)data.JournalOpen=false;
        UIState next=null;
        if(Main.playerInventory && !Main.mapFullscreen && !player.dead)
        {
            if(data.JournalOpen && data.ActivePet!=null && player.chest==-1)next=journal;
            else if(FamiliarStorage.IsSpecial(player.chest))next=chest;
        }
        if(ui.CurrentState!=next)ui.SetState(next);
        if(next!=null)ui.Update(gameTime);
    }
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index=layers.FindIndex(l=>l.Name=="Vanilla: Mouse Text");
        if(index<0)return;
        layers.Insert(index,new LegacyGameInterfaceLayer("helluvia01: Familiar journal",()=>
        {
            if(ui?.CurrentState!=null && lastTime!=null)
            {
                FamiliarUIArt.PendingTip=null;
                FamiliarUIArt.DrawScale=ui.CurrentState==journal?journal.Scale:1f;
                try{ui.Draw(Main.spriteBatch,lastTime);FamiliarUIArt.DrawTooltip(Main.spriteBatch,ui.CurrentState.GetDimensions().ToRectangle());}
                finally{FamiliarUIArt.DrawScale=1f;FamiliarUIArt.PendingTip=null;}
            }
            return true;
        },InterfaceScaleType.UI));
    }
}

internal static class FamiliarUIArt
{
    internal static float DrawScale=1f;
    internal static string PendingTip;
    internal static void DrawTooltip(SpriteBatch sb,Rectangle area)
    {
        if(string.IsNullOrWhiteSpace(PendingTip))return;
        var font=FontAssets.MouseText.Value;const float scale=.82f;const int pad=8;
        int maxWidth=Math.Max(40,Math.Min(315,area.Width-2*pad-8));
        var lines=new List<string>();string line="";
        foreach(string word in PendingTip.Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            string next=line.Length==0?word:line+" "+word;
            if(line.Length>0&&font.MeasureString(next).X*scale>maxWidth){lines.Add(line);line=word;}else line=next;
        }
        if(line.Length>0)lines.Add(line);if(lines.Count==0)return;
        float lh=font.MeasureString("Ag").Y*scale+2;
        int w=0;foreach(string text in lines)w=Math.Max(w,(int)Math.Ceiling(font.MeasureString(text).X*scale));
        w=Math.Min(maxWidth,w)+2*pad;int h=(int)Math.Ceiling(lh*lines.Count)+2*pad;
        int x=Math.Clamp((int)Main.MouseScreen.X+16,area.Left,Math.Max(area.Left,area.Right-w-3));
        int y=(int)Main.MouseScreen.Y+22;if(y+h>area.Bottom)y=(int)Main.MouseScreen.Y-h-8;
        y=Math.Clamp(y,area.Top,Math.Max(area.Top,area.Bottom-h-3));
        Panel(sb,new Rectangle(x,y,w,h),new Color(255,246,231));
        for(int i=0;i<lines.Count;i++)
        {float fit=Math.Min(scale,maxWidth/Math.Max(1f,font.MeasureString(lines[i]).X));Text(sb,lines[i],new Vector2(x+pad,y+pad+i*lh),fit);}
    }
    public static readonly Color Ink=new(81,55,50), Paper=new(255,239,216), Border=new(130,92,87), Rose=new(191,133,145), Muted=new(223,202,183), Lilac=new(208,183,201);
    public static void Rect(SpriteBatch sb,Rectangle r,Color color)
    {if(r.Width>0&&r.Height>0)sb.Draw(TextureAssets.MagicPixel.Value,r,new Rectangle(0,0,1,1),color);}
    public static Rectangle Bounds(UIElement e)=>e.GetDimensions().ToRectangle();
    public static void Text(SpriteBatch sb,string text,Vector2 pos,float scale=.8f,Color? color=null)
    {sb.DrawString(FontAssets.MouseText.Value,text,pos,color??Ink,0,Vector2.Zero,scale,SpriteEffects.None,0);}
    public static void Center(SpriteBatch sb,string text,Rectangle r,float scale=.8f,Color? color=null)
    {
        scale*=DrawScale;var font=FontAssets.MouseText.Value;Vector2 size=font.MeasureString(text)*scale;
        if(size.X>0 && size.Y>0){scale*=Math.Min(1,Math.Min(Math.Max(0,r.Width-8)/size.X,Math.Max(0,r.Height-4)/size.Y));size=font.MeasureString(text)*scale;}
        Text(sb,text,new Vector2(r.Center.X-size.X/2,r.Center.Y-size.Y/2),scale,color);
    }
    public static void FitLeft(SpriteBatch sb,string text,Rectangle r,float scale=.8f,Color? color=null)
    {
        scale*=DrawScale;var font=FontAssets.MouseText.Value;Vector2 size=font.MeasureString(text)*scale;
        if(size.X>0 && size.Y>0){scale*=Math.Min(1,Math.Min(Math.Max(0,r.Width-2)/size.X,Math.Max(0,r.Height-1)/size.Y));size=font.MeasureString(text)*scale;}
        Text(sb,text,new Vector2(r.X,r.Y+(r.Height-size.Y)/2),scale,color);
    }
    public static void Panel(SpriteBatch sb,Rectangle r,Color fill)
    {
        Rect(sb,r,Border);Rect(sb,new Rectangle(r.X+2,r.Y+2,r.Width-4,r.Height-4),fill);
    }
    public static FamiliarPlayer Data=>Main.LocalPlayer.GetModPlayer<FamiliarPlayer>();
}
internal sealed class FamiliarPanel : UIElement
{
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);FamiliarUIArt.Panel(sb,r,FamiliarUIArt.Paper);
        FamiliarUIArt.Rect(sb,new Rectangle(r.X+8,r.Y+8,r.Width-16,3),FamiliarUIArt.Rose);
        FamiliarUIArt.Rect(sb,new Rectangle(r.X+8,r.Bottom-11,r.Width-16,3),FamiliarUIArt.Rose);
        // Four silver/brass corner ornaments, procedural.
        foreach(var p in new[]{new Point(r.X+4,r.Y+4),new Point(r.Right-13,r.Y+4),new Point(r.X+4,r.Bottom-13),new Point(r.Right-13,r.Bottom-13)})
            FamiliarUIArt.Rect(sb,new Rectangle(p.X,p.Y,9,9),new Color(197,171,139));
    }
    public override void Update(GameTime gameTime){base.Update(gameTime);if(IsMouseHovering)Main.LocalPlayer.mouseInterface=true;}
}
internal abstract class FamiliarHoverButton : UIElement
{
    private double hoverMs;
    protected abstract string Tooltip {get;}
    public override void Update(GameTime time)
    {
        base.Update(time);
        if(IsMouseHovering){Main.LocalPlayer.mouseInterface=true;hoverMs+=Math.Min(100,time.ElapsedGameTime.TotalMilliseconds);}
        else hoverMs=0;
    }
    protected void ShowTip(){if(IsMouseHovering&&hoverMs>=550)FamiliarUIArt.PendingTip=Tooltip;}
    public override void LeftMouseDown(UIMouseEvent evt){hoverMs=0;base.LeftMouseDown(evt);}
    public override void OnDeactivate(){hoverMs=0;base.OnDeactivate();}
}
internal sealed class FamiliarButton : FamiliarHoverButton
{
    private readonly Func<string> caption;private readonly Action action;private readonly Func<bool> enabled;private readonly string tipKey;
    public FamiliarButton(Func<string> caption,Action action,Func<bool> enabled=null,string tipKey=null){this.caption=caption;this.action=action;this.enabled=enabled??(()=>true);this.tipKey=tipKey;}
    protected override string Tooltip=>FamiliarText.Get("Tip_"+(tipKey??(caption() switch {"←"=>"Previous","→"=>"Next",_=>"Action"})));
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);bool active=enabled();
        FamiliarUIArt.Panel(sb,r,active?(IsMouseHovering?FamiliarUIArt.Lilac:FamiliarUIArt.Muted):new Color(205,193,184));
        FamiliarUIArt.Center(sb,caption(),r,.78f,active?FamiliarUIArt.Ink:new Color(139,121,115));ShowTip();
    }
    public override void LeftClick(UIMouseEvent evt){base.LeftClick(evt);if(!enabled())return;action();SoundEngine.PlaySound(SoundID.MenuTick);}
}
internal sealed class FamiliarNavTile : FamiliarHoverButton
{
    private readonly string title,hint;private readonly Action action;
    public FamiliarNavTile(string title,string hint,Action action){this.title=title;this.hint=hint;this.action=action;}
    protected override string Tooltip=>FamiliarText.Get("Tip_"+title);
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);
        FamiliarUIArt.Panel(sb,r,IsMouseHovering?FamiliarUIArt.Lilac:new Color(246,224,205));
        FamiliarUIArt.FitLeft(sb,FamiliarText.Get(title),new Rectangle(r.X+5,r.Y+2,r.Width-10,Math.Max(8,(int)(r.Height*.46f))),.86f);
        FamiliarUIArt.FitLeft(sb,FamiliarText.Get(hint),new Rectangle(r.X+5,r.Y+(int)(r.Height*.55f),r.Width-10,Math.Max(6,(int)(r.Height*.35f))),.62f);ShowTip();
    }
    public override void LeftClick(UIMouseEvent evt){base.LeftClick(evt);action();SoundEngine.PlaySound(SoundID.MenuTick);}
}
internal sealed class FamiliarMirrorButton : FamiliarHoverButton
{
    private readonly Action action;
    public FamiliarMirrorButton(Action action){this.action=action;}
    protected override string Tooltip=>FamiliarText.Get("Tip_SkinsTitle");
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);FamiliarUIArt.Panel(sb,r,IsMouseHovering?FamiliarUIArt.Lilac:new Color(246,224,205));
        float k=r.Height/42f;int x=r.X+(int)(8*k),y=r.Y+(int)(5*k);
        Color frame=new(153,111,85),glass=new(185,211,211),shine=new(244,251,245);
        void P(int a,int b,int w,int h,Color c)=>FamiliarUIArt.Rect(sb,new Rectangle(x+(int)(a*k),y+(int)(b*k),Math.Max(1,(int)(w*k)),Math.Max(1,(int)(h*k))),c);
        P(7,0,12,2,frame);P(4,2,18,3,frame);P(2,5,22,17,frame);P(4,22,18,3,frame);P(7,25,12,2,frame);
        P(6,5,14,17,glass);P(4,8,2,11,glass);P(20,8,2,11,glass);P(8,7,3,9,shine);P(11,7,3,3,shine);
        P(11,27,4,5,frame);P(5,32,16,2,frame);
        FamiliarUIArt.FitLeft(sb,FamiliarText.Get("SkinsTitle"),new Rectangle(r.X+(int)(40*k),r.Y+2,r.Width-(int)(47*k),Math.Max(8,(int)(19*k))),.88f);
        FamiliarUIArt.FitLeft(sb,FamiliarText.Get("NavWardrobe"),new Rectangle(r.X+(int)(40*k),r.Y+(int)(24*k),r.Width-(int)(47*k),Math.Max(6,(int)(14*k))),.65f);ShowTip();
    }
    public override void LeftClick(UIMouseEvent evt){base.LeftClick(evt);action();SoundEngine.PlaySound(SoundID.MenuTick);}
}
internal sealed class FamiliarLabel : UIElement
{
    private readonly Func<string> value;private readonly float scale;private readonly bool centered;
    public FamiliarLabel(Func<string> value,float scale=.8f,bool centered=false){this.value=value;this.scale=scale;this.centered=centered;IgnoresMouseInteraction=true;}
    protected override void DrawSelf(SpriteBatch sb)
    {
        if(centered)FamiliarUIArt.Center(sb,value(),FamiliarUIArt.Bounds(this),scale);
        else FamiliarUIArt.FitLeft(sb,value(),FamiliarUIArt.Bounds(this),scale);
    }
}
internal sealed class FamiliarSlot : UIElement
{
    private readonly int index;private readonly bool filter,supply;
    private Item[] Items=>supply?FamiliarUIArt.Data.Work.Supplies:filter?FamiliarUIArt.Data.Filters:FamiliarUIArt.Data.Bag;
    public FamiliarSlot(int index,bool filter,bool supply=false){this.index=index;this.filter=filter;this.supply=supply;}
    private bool LockedBonus=>!filter && !supply && index>=FamiliarUIArt.Data.BagCapacity;
    private bool Editable=>Main.netMode==NetmodeID.SinglePlayer && FamiliarUIArt.Data.ActivePet!=null && FamiliarUIArt.Data.JournalOpen && Main.LocalPlayer.chest==-1;
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);var item=Items[index];
        FamiliarUIArt.Panel(sb,r,LockedBonus?new Color(200,191,185):IsMouseHovering?FamiliarUIArt.Lilac:(filter?new Color(235,211,219):new Color(232,214,188)));
        if(item.IsAir)
        {
            if(filter)FamiliarUIArt.Center(sb,"+",r,1f,FamiliarUIArt.Rose);
            else if(LockedBonus){FamiliarUIArt.Center(sb,"×",r,.85f,new Color(145,133,126));if(IsMouseHovering)FamiliarUIArt.PendingTip=FamiliarText.Get("Tip_BagBonusSlot");}
            return;
        }
        Main.instance.LoadItem(item.type);var tex=TextureAssets.Item[item.type].Value;
        var frame=Main.itemAnimations[item.type]?.GetFrame(tex)??tex.Bounds;
        float iconSize=Math.Max(1,Math.Min(29f*FamiliarUIArt.DrawScale,Math.Min(r.Width,r.Height)-6));float scale=Math.Min(iconSize/frame.Width,iconSize/frame.Height);
        sb.Draw(tex,r.Center.ToVector2(),frame,Color.White,0,new Vector2(frame.Width,frame.Height)/2,scale,SpriteEffects.None,0);
        if(!filter&&item.stack>1){int h=Math.Max(1,(int)(12*FamiliarUIArt.DrawScale));FamiliarUIArt.FitLeft(sb,item.stack.ToString(),new Rectangle(r.X+2,r.Bottom-h-2,r.Width-4,h),.65f);}
        if(IsMouseHovering){Main.HoverItem=item.Clone();Main.hoverItemName=item.Name;}
    }
    public override void Update(GameTime time){base.Update(time);if(IsMouseHovering)Main.LocalPlayer.mouseInterface=true;}
    public override void LeftClick(UIMouseEvent evt)
    {
        base.LeftClick(evt);if(!Editable)return;
        var mouse=Main.mouseItem;var items=Items;
        if(filter)
        {
            // A ghost template, not an actual item stack. Clicking with an empty
            // cursor clears the filter. The player's cursor item never changes.
            if(mouse.IsAir)items[index]=new Item();
            else if(FamiliarInventory.IsFilterable(mouse))
            {var template=mouse.Clone();template.stack=1;template.favorited=false;items[index]=template;}
            else return;
        }
        else
        {
            // Expired bonus slots are withdraw-only, including swaps and stacking.
            if(LockedBonus && !mouse.IsAir)return;
            if(!mouse.IsAir && mouse.favorited)return;
            if(supply && !FamiliarWork.Accept(index,mouse)){Main.NewText(FamiliarText.Get("WorkWrongSupply"),Color.Salmon);return;}
            if(supply)FamiliarUIArt.Data.ActivePet?.CancelJob();
            if(mouse.IsAir || items[index].IsAir)
            {Main.mouseItem=items[index];items[index]=mouse;}
            else if(FamiliarInventory.Compatible(items[index],mouse))
            {ItemLoader.TryStackItems(items[index],mouse,out _);if(mouse.stack<=0)mouse.TurnToAir();}
            else {Main.mouseItem=items[index];items[index]=mouse;}
            Recipe.FindRecipes();
        }
        SoundEngine.PlaySound(SoundID.Grab);
    }
    public override void RightClick(UIMouseEvent evt)
    {
        base.RightClick(evt);if(!Editable)return;
        if(filter){Items[index]=new Item();SoundEngine.PlaySound(SoundID.MenuTick);return;}
        // Bag split-to-cursor. No vanilla chest/inventory context or hidden shift-click path.
        var item=Items[index];var mouse=Main.mouseItem;if(item.IsAir)return;
        if(supply)FamiliarUIArt.Data.ActivePet?.CancelJob();
        if(mouse.IsAir)
        {
            Main.mouseItem=ItemLoader.TransferWithLimit(item,1);
            if(item.stack<=0)item.TurnToAir();
        }
        else if(FamiliarInventory.Compatible(mouse,item))
        {ItemLoader.StackItems(mouse,item,out _,numToTransfer:1);if(item.stack<=0)item.TurnToAir();}
        else return;
        Recipe.FindRecipes();SoundEngine.PlaySound(SoundID.Grab);
    }
}
internal sealed class FamiliarPortrait : UIElement
{
    private readonly Action select;
    public FamiliarPortrait(Action select=null){this.select=select;}
    public override void LeftClick(UIMouseEvent evt){base.LeftClick(evt);select?.Invoke();}
    public override void Update(GameTime time){base.Update(time);if(IsMouseHovering)Main.LocalPlayer.mouseInterface=true;}
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);var skin=FamiliarSkins.Resolve(FamiliarUIArt.Data.SkinId);
        string path=skin.UI("helluvia01","SkinCard_Selected");
        if(!ModContent.HasAsset(path))path=FamiliarSkins.Munchkin.UI("helluvia01","SkinCard_Selected");
        var tex=ModContent.Request<Texture2D>(path).Value;
        sb.Draw(tex,r,Color.White);
        int left=(int)(r.Width*.58f);
        FamiliarUIArt.FitLeft(sb,FamiliarText.Get(skin.NameKey),new Rectangle(r.X+left,r.Y+(int)(r.Height*.16f),r.Width-left-3,(int)(r.Height*.2f)),.55f);
        FamiliarUIArt.FitLeft(sb,FamiliarText.Get(select!=null?"SkinChange":"SkinActive"),new Rectangle(r.X+left,r.Y+(int)(r.Height*.65f),r.Width-left-3,(int)(r.Height*.2f)),.60f);
    }
}
// A dedicated drag handle: pressing item slots or buttons never moves the journal.
internal sealed class FamiliarDragHandle : UIElement
{
    private readonly Func<string> title;
    private readonly Action<Vector2> begin;
    private readonly Action end;
    public FamiliarDragHandle(Func<string> title,Action<Vector2> begin,Action end)
    {this.title=title;this.begin=begin;this.end=end;}
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);
        if(IsMouseHovering)FamiliarUIArt.Rect(sb,r,new Color(246,224,205));
        // A small grip signals that the title is draggable, not a button.
        for(int y=0;y<3;y++)for(int x=0;x<2;x++)
            FamiliarUIArt.Rect(sb,new Rectangle(r.X+3+x*4,r.Y+Math.Max(2,(r.Height-10)/2)+y*3,2,2),FamiliarUIArt.Rose);
        FamiliarUIArt.FitLeft(sb,title(),new Rectangle(r.X+16,r.Y,r.Width-17,r.Height),.96f);
    }
    public override void LeftMouseDown(UIMouseEvent evt){base.LeftMouseDown(evt);begin(evt.MousePosition);}
    public override void LeftMouseUp(UIMouseEvent evt){base.LeftMouseUp(evt);end();}
    public override void Update(GameTime time){base.Update(time);if(IsMouseHovering)Main.LocalPlayer.mouseInterface=true;}
}
// A small resize grip in the outer frame. Capture is owned by JournalState, not
// this element, because the layout is rebuilt while the mouse is held.
internal sealed class FamiliarResizeHandle : FamiliarHoverButton
{
    private readonly Action<Vector2> begin;
    public FamiliarResizeHandle(Action<Vector2> begin){this.begin=begin;}
    protected override string Tooltip=>FamiliarText.Get("Tip_ResizeCorner");
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);
        var color=IsMouseHovering?FamiliarUIArt.Ink:new Color(155,122,103);
        int step=Math.Max(1,r.Width/5);
        for(int i=1;i<=3;i++)for(int j=1;j<=4-i;j++)
            FamiliarUIArt.Rect(sb,new Rectangle(r.Right-1-i*step,r.Bottom-1-j*step,step,step),color);
        ShowTip();
    }
    public override void LeftMouseDown(UIMouseEvent evt){base.LeftMouseDown(evt);begin(evt.MousePosition);}
}
internal sealed class JournalState : UIState
{
    private const int W=382,H=408,LogWidth=312,LogRows=12;
    private enum Page { Companion, Settings, Analytics, Discoveries, Explore, OreRules, Sources, Bosses, TestDetails, Skins, Commands, FAQ, FAQTopic, Loot, Care, Presets, Work, Bag, Research, Help, Garden, Habits, Accessories, LanternColor }
    private Page colorReturn=Page.Research;
    private int bossIndex,skinIndex,orePage,detailPage,commandPage,faqIndex;
    private Page page,requested;
    private FamiliarPanel panel;
    private bool dragging,resizing;
    private Vector2 resizeStart,resizeAnchor;
    private float resizeStartScale;
    private float layoutScale=1f;
    internal float Scale=>layoutScale;
    private int layoutWidth=W;
    private long logEnd;
    private bool LogPage=>page is Page.Analytics or Page.Sources or Page.Bosses or Page.TestDetails;
    private float MaxFit=1.6f;
    private Vector2 offset;
    public override void OnInitialize()
    {
        panel=new FamiliarPanel();panel.Width.Set(W,0);panel.Height.Set(H,0);Append(panel);
        BuildPage();
    }
    public override void OnActivate(){base.OnActivate();dragging=resizing=false;requested=Page.Companion;logEnd=0;}
    public override void OnDeactivate(){dragging=resizing=false;base.OnDeactivate();}
    public override void Update(GameTime time)
    {
        // Apply the normalized position before children update. GetDimensions is
        // expressed in UI coordinates, as is the mouse position during UI update.
        var area=GetDimensions();var data=FamiliarUIArt.Data;
        if(data.HelpPageRequest!=0){requested=data.HelpPageRequest switch {1=>Page.Commands,3=>Page.Work,_=>Page.FAQ};data.HelpPageRequest=0;}
        bool rebuild=page!=requested;page=requested;
        int width=LogPage&&data.ShowCombatLog?W+LogWidth:W;
        MaxFit=Math.Max(.05f,Math.Min(1.6f,Math.Min((area.Width-8)/width,(area.Height-8)/H)));
        if(rebuild || width!=layoutWidth)resizing=false;
        if(resizing)
        {
            if(!Main.mouseLeft || !Main.hasFocus)resizing=false;
            else
            {
                Main.LocalPlayer.mouseInterface=true;
                Vector2 diagonal=new(width,H);
                float delta=Vector2.Dot(Main.MouseScreen-resizeStart,diagonal)/diagonal.LengthSquared();
                float target=Math.Clamp(resizeStartScale+delta,.70f,Math.Max(.70f,MaxFit));
                data.JournalZoom=Math.Clamp((int)Math.Round(target*100),70,160);
            }
        }
        float fit=Math.Min(data.JournalZoom/100f,MaxFit);
        if(Math.Abs(fit-layoutScale)>.001f || width!=layoutWidth || rebuild)
        {
            layoutScale=fit;layoutWidth=width;dragging=false;
            panel.Width.Set(width*fit,0);panel.Height.Set(H*fit,0);BuildPage();panel.Recalculate();
        }
        float maxX=Math.Max(0,area.Width-layoutWidth*layoutScale-4),maxY=Math.Max(0,area.Height-H*layoutScale-4);
        if(resizing)
        {
            // Keep the original upper-left corner fixed until a screen edge forces it inward.
            if(maxX>0)data.JournalX=Math.Clamp((resizeAnchor.X-2)/maxX,0,1);
            if(maxY>0)data.JournalY=Math.Clamp((resizeAnchor.Y-2)/maxY,0,1);
        }
        if(dragging)
        {
            if(!Main.mouseLeft)dragging=false;
            else
            {
                Main.LocalPlayer.mouseInterface=true;
                var desired=Main.MouseScreen-offset-area.Position();
                if(maxX>0)data.JournalX=Math.Clamp((desired.X-2)/maxX,0,1);
                if(maxY>0)data.JournalY=Math.Clamp((desired.Y-2)/maxY,0,1);
            }
        }
        float x=2+data.JournalX*maxX,y=2+data.JournalY*maxY;
        if(Math.Abs(panel.Left.Pixels-x)>.1f || Math.Abs(panel.Top.Pixels-y)>.1f)
        {panel.Left.Set(x,0);panel.Top.Set(y,0);panel.Recalculate();}
        base.Update(time);
    }
    private void BuildPage()
    {
        panel.RemoveAllChildren();
        Add(new FamiliarDragHandle(()=>FamiliarText.Get(page switch {Page.Companion=>"JournalHome",Page.Bag=>"BagTitle",Page.Research=>"ResearchTitle",Page.Help=>"HelpTitle",Page.Garden=>"GardenTitle",Page.Habits=>"HabitsTitle",Page.Accessories=>"AccessoriesTitle",Page.LanternColor=>"LanternTintTitle",Page.Commands=>"CommandsTitle",Page.FAQ=>"FAQTitle",Page.FAQTopic=>"FAQTitle",Page.Loot=>"LootTitle",Page.Care=>"CareTitle",Page.Presets=>"PresetsTitle",Page.Work=>"WorkTitle",Page.Settings=>"SettingsTitle",Page.Analytics=>"AnalyticsTitle",Page.Discoveries=>"DiscoveriesTitle",Page.Explore=>"ExploreSettings",Page.OreRules=>"OreRulesTitle",Page.Sources=>"SourcesTitle",Page.Bosses=>"BossHistoryTitle",Page.TestDetails=>"TestDetailsTitle",_=>"SkinsTitle"})+(page==Page.Companion?" · v0.9.11":""),
            mouse=>{resizing=false;dragging=true;offset=mouse-panel.GetDimensions().Position();},()=>dragging=false),12,11,280,28);
        Add(new FamiliarButton(()=>FamiliarText.Get("NavHome"),()=>requested=Page.Companion,tipKey:"NavHome"),298,11,38,26);
        Button("Close",()=>FamiliarUIArt.Data.JournalOpen=false,342,11,28,26);
        switch(page)
        {
            case Page.Bag:BuildBag();break;
            case Page.Research:BuildResearch();break;
            case Page.Help:BuildHelp();break;
            case Page.Garden:BuildGarden();break;
            case Page.Habits:BuildHabits();break;
            case Page.Accessories:BuildAccessories();break;
            case Page.LanternColor:BuildLanternColor();break;
            case Page.Settings:BuildSettings();break;
            case Page.Analytics:BuildAnalytics();break;
            case Page.Discoveries:BuildDiscoveries();break;
            case Page.Explore:BuildExplore();break;
            case Page.OreRules:BuildOreRules();break;
            case Page.Sources:BuildSources();break;
            case Page.Bosses:BuildBosses();break;
            case Page.TestDetails:BuildTestDetails();break;
            case Page.Skins:BuildSkins();break;
            case Page.Commands:BuildCommands();break;
            case Page.FAQ:BuildFAQ();break;
            case Page.FAQTopic:BuildFAQTopic();break;
            case Page.Loot:BuildLoot();break;
            case Page.Care:BuildCare();break;
            case Page.Presets:BuildPresets();break;
            case Page.Work:BuildWork();break;
            default:BuildCompanion();break;
        }
        if(LogPage&&FamiliarUIArt.Data.ShowCombatLog)BuildCombatLog();
        Add(new FamiliarResizeHandle(mouse=>{
            dragging=false;resizing=true;resizeStart=mouse;resizeStartScale=layoutScale;
            resizeAnchor=panel.GetDimensions().Position()-GetDimensions().Position();
        }),layoutWidth-13,H-13,13,13);
    }
    private void BuildCompanion()
    {
        Add(new FamiliarPortrait(),14,44,180,116);
        Label(()=>FamiliarText.Get("PetName",FamiliarUIArt.Data.DisplayName),204,45,164,23,.88f);
        Label(()=>FamiliarText.Get("CareMood",FamiliarUIArt.Data.Care.Mood(FamiliarUIArt.Data)),204,70,164,20,.75f);
        Label(()=>FamiliarText.Get("Bond",FamiliarUIArt.Data.Bond),204,93,164,20,.75f);
        Add(new FamiliarButton(()=>FamiliarText.Get("Feed"),()=>FamiliarUIArt.Data.Feed(),()=>FamiliarUIArt.Data.CanFeed,tipKey:"Feed"),204,119,164,28);
        Label(()=>FamiliarUIArt.Data.ModeLabel,14,165,354,24,.84f);
        Add(new FamiliarMirrorButton(()=>{skinIndex=FamiliarSkins.Index(FamiliarSkins.Resolve(FamiliarUIArt.Data.SkinId));requested=Page.Skins;}),14,195,174,42);
        Tile("CareTitle","NavCare",Page.Care,194,195);
        Tile("BagTitle","NavBag",Page.Bag,14,243);
        Tile("ResearchTitle","NavResearch",Page.Research,194,243);
        Tile("AnalyticsTitle","NavCombat",Page.Analytics,14,291);
        Tile("WorkTitleShort","NavWork",Page.Work,194,291);
        Button("SettingsTitle",()=>requested=Page.Settings,14,345,174,33);
        Button("HelpTitle",()=>requested=Page.Help,194,345,174,33);
    }
    private void Tile(string title,string hint,Page target,int x,int y)
    {Add(new FamiliarNavTile(title,hint,()=>requested=target),x,y,174,42);}
    private void BuildBag()
    {
        var data=FamiliarUIArt.Data;
        Label(()=>FamiliarText.Get("Bag",data.BagCapacity),14,45,354,21,.86f);
        for(int i=0;i<FamiliarSettings.BagSize;i++)Add(new FamiliarSlot(i,false),14+(i%5)*43,71+(i/5)*39,38,36);
        Label(()=>data.BagBonusLabel,14,189,216,20,.78f);
        for(int i=FamiliarSettings.BagSize;i<FamiliarSettings.ExpandedBagSize;i++)
        {int extra=i-FamiliarSettings.BagSize;Add(new FamiliarSlot(i,false),14+(extra%5)*43,212+(extra/5)*39,38,36);}
        Label(()=>FamiliarText.Get("Filters"),238,71,130,21,.77f);
        for(int i=0;i<FamiliarSettings.FilterSize;i++)Add(new FamiliarSlot(i,true),238+(i%2)*43,96+(i/2)*39,38,36);
        Add(new FamiliarLongText(()=>FamiliarText.Get(Main.netMode==NetmodeID.SinglePlayer?"FilterHint":"Multiplayer"),.69f),238,214,130,73);
        Func<bool> sp=()=>Main.netMode==NetmodeID.SinglePlayer;
        Toggle("AutoCollect",()=>data.AutoCollect,v=>data.AutoCollect=v,14,295,174,sp);
        Toggle("AutoDeposit",()=>data.AutoDeposit,v=>{data.AutoDeposit=v;data.ActivePet?.CancelJob();},194,295,174,sp);
        Button("LootTitle",()=>requested=Page.Loot,14,330,354,30);
        Button("Back",()=>requested=Page.Companion,14,372,354,25);
    }
    private void BuildResearch()
    {
        var data=FamiliarUIArt.Data;
        Label(()=>data.ModeLabel,14,48,354,26,.88f);
        Add(new FamiliarButton(()=>FamiliarText.Get("LanternMode")+": "+FamiliarText.Get(data.LightMode?"On":"Off"),data.ToggleLantern,tipKey:"LanternMode"),14,82,174,32);
        Add(new FamiliarButton(()=>FamiliarText.Get("StayMode")+": "+FamiliarText.Get(data.StayMode?"On":"Off"),data.ToggleStay,tipKey:"StayMode"),194,82,174,32);
        Button("Recall",()=>data.SetMode(FamiliarTask.Follow),14,121,354,30);
        Tile("DiscoveriesTitle","NavFinds",Page.Discoveries,14,165);
        Tile("ExploreSettings","NavLight",Page.Explore,194,165);
        Tile("OreRulesTitle","NavOre",Page.OreRules,14,213);
        Toggle("SearchOre",()=>data.SearchOre,v=>data.SearchOre=v,194,213,174);
        Toggle("SearchChests",()=>data.SearchChests,v=>data.SearchChests=v,194,245,174);
        Toggle("Markers",()=>data.ShowMarkers,v=>data.ShowMarkers=v,14,279,174);
        Button("LanternRGB",()=>{colorReturn=Page.Research;requested=Page.LanternColor;},194,279,174,28);
        Stepper("Brightness",()=>data.LanternBrightness,v=>data.LanternBrightness=v,315);
        Button("Back",()=>requested=Page.Companion,14,372,354,25);
    }
    private void BuildHelp()
    {
        Tile("FAQTitle","NavFaq",Page.FAQ,14,54);
        Tile("CommandsTitle","NavCommands",Page.Commands,194,54);
        Add(new FamiliarLongText(()=>FamiliarPlayer.KeySummary(),.88f),14,116,354,68);
        Add(new FamiliarLongText(()=>FamiliarText.Get("NavHelpText"),.85f),14,196,354,126);
        Button("Back",()=>requested=Page.Companion,14,372,354,25);
    }

    private void BuildSettings()
    {
        var data=FamiliarUIArt.Data;
        Label(()=>FamiliarText.Get("NavBehavior"),14,46,354,23,.9f);
        Toggle("Quiet",()=>data.Quiet,v=>data.Quiet=v,14,79,174);
        if(!data.IsManul&&!data.IsWeasel)Toggle("Meme",()=>data.MemeEnabled,v=>data.MemeEnabled=v,194,79,174);
        Toggle("CombatDialogue",()=>data.CombatDialogue,v=>data.CombatDialogue=v,14,113,174);
        Toggle("AmbientDialogue",()=>data.AmbientDialogue,v=>data.AmbientDialogue=v,194,113,174);
        Toggle("Celebrations",()=>data.Celebrations,v=>data.Celebrations=v,14,147,354);
        Stepper("TalkFrequency",()=>data.TalkFrequency,v=>data.TalkFrequency=v,183);
        Stepper("Autonomy",()=>data.Care.Autonomy,v=>{data.Care.Autonomy=v;data.ActivePet?.CancelJob();},215);
        Button("PresetsTitle",()=>requested=Page.Presets,14,254,354,30);
        Button("ResetJournalPosition",()=>{data.JournalX=.5f;data.JournalY=.5f;},14,292,354,28);
        Toggle("ShowCombatLog",()=>data.ShowCombatLog,v=>data.ShowCombatLog=v,14,326,354);
        Button("Back",()=>requested=Page.Companion,14,372,354,25);
    }

    private void BuildDiscoveries()
    {
        var discoveries=FamiliarUIArt.Data.Discoveries;
        Label(()=>{var pet=FamiliarUIArt.Data.ActivePet;if(pet==null||!pet.Brain.Discovery.HasValue)return FamiliarText.Get("DiscoverySession");var point=pet.Brain.Discovery.Value;return FamiliarText.Get("GuideDistance",(int)(Main.LocalPlayer.Distance(point.ToVector2()*16+new Vector2(8,8))/16),pet.Brain.GuidanceLabel);},14,46,354,20,.75f);
        for(int i=0;i<8;i++)
        {
            int index=i;
            Label(()=>{
                if(index>=discoveries.Entries.Count)return index==0?FamiliarText.Get("NoDiscoveries"):"";
                var entry=discoveries.Entries[index];
                bool valid=FamiliarSensor.IsTarget(entry.Tile,entry.Chest);
                return FamiliarText.Get("DiscoveryRow",entry.Chest?FamiliarText.Get("DiscoveryChest"):FamiliarOreRules.Display(entry.Resource),entry.Tile.X,entry.Tile.Y,
                    FamiliarText.Get(valid?"DiscoveryPresent":"DiscoveryGone"));
            },14,77+i*32,354,25,.75f);
        }
        Button("ClearDiscoveries",discoveries.Clear,14,338,174,26);
        Button("OreRulesTitle",()=>requested=Page.OreRules,194,338,174,26);
        Button("Back",()=>requested=Page.Research,14,372,354,25);
    }
    private void Stepper(string key,Func<int> get,Action<int> set,int y)
    {
        Label(()=>FamiliarText.Get(key),14,y,220,26,.76f);
        Add(new FamiliarButton(()=>"−",()=>set(Math.Max(0,get()-10)),()=>get()>0,tipKey:"Step"+key),238,y,30,26);
        Add(new FamiliarLabel(()=>get()+"%",.78f,true),270,y,64,26);
        Add(new FamiliarButton(()=>"+",()=>set(Math.Min(100,get()+10)),()=>get()<100,tipKey:"Step"+key),338,y,30,26);
    }
    private void BuildAnalytics()
    {
        var tests=FamiliarUIArt.Data.Tests;
        Label(()=>FamiliarText.Get("Dps",(int)FamiliarUIArt.Data.Combat.Dps)+" · "+FamiliarText.Get("Peak",(int)FamiliarUIArt.Data.Combat.Peak)+" · "+FamiliarText.Get("TestStatus",tests.Active?tests.Remaining:0),14,46,354,23,.76f);
        foreach(int duration in new[]{10,30,60})
        {
            int x=14+(duration==10?0:duration==30?1:2)*118;
            Add(new FamiliarButton(()=>FamiliarText.Get("TestButton",duration),()=>
            {if(tests.Begin(Main.LocalPlayer,duration))Main.NewText(FamiliarText.Get("TestStarted",duration),Color.Wheat);},()=>!tests.Active,tipKey:"TestButton"),x,71,112,26);
        }
        Add(new FamiliarButton(()=>FamiliarText.Get("CancelTest"),()=>{if(tests.Cancel())Main.NewText(FamiliarText.Get("TestCancelled"),Color.Wheat);},()=>tests.Active,tipKey:"CancelTest"),14,103,174,26);
        Button("TestDetailsTitle",()=>{detailPage=0;requested=Page.TestDetails;},194,103,174,26);
        TestCard(()=>tests.Latest,"LastTest",132);
        TestCard(()=>tests.Previous,"PreviousTest",216);
        Label(()=>tests.Comparison(),14,299,354,18,.78f);
        Label(()=>tests.Conditions(),14,319,354,18,.7f);
        Button("SourcesTitle",()=>requested=Page.Sources,14,341,174,26);
        Button("BossHistoryTitle",()=>{bossIndex=0;requested=Page.Bosses;},194,341,174,26);
        Button("Back",()=>requested=Page.Companion,14,372,354,25);
    }
    private void BuildCombatLog()
    {
        var log=FamiliarUIArt.Data.CombatLog;
        int x=W+5;
        Add(new FamiliarPanel{IgnoresMouseInteraction=true},x,10,LogWidth-14,H-20);
        Label(()=>FamiliarText.Get("LogTitle"),x+10,20,LogWidth-34,24,.92f);
        Label(()=>FamiliarText.Get(logEnd==0?"LogLive":"LogHistory",log.Count,FamiliarCombatLog.Capacity),x+10,46,LogWidth-34,20,.72f);
        long End()=>logEnd==0?log.Newest:Math.Clamp(logEnd,log.Oldest,Math.Max(log.Oldest,log.Newest));
        for(int i=0;i<LogRows;i++)
        {
            int row=i;
            Add(new FamiliarLogRow(()=>log.TryGet(End()-row,out var entry)?entry:null,row),x+10,70+row*24,LogWidth-34,22);
        }
        Add(new FamiliarButton(()=>"←",()=>logEnd=End()-LogRows,()=>log.Count>0&&End()-LogRows>=log.Oldest,"LogOlder"),x+10,364,42,27);
        Add(new FamiliarButton(()=>FamiliarText.Get("LogFollow"),()=>logEnd=0,()=>logEnd!=0,"LogFollow"),x+56,364,100,27);
        Add(new FamiliarButton(()=>"→",()=>{long next=End()+LogRows;logEnd=next>=log.Newest?0:next;},()=>logEnd!=0,"LogNewer"),x+160,364,42,27);
        Add(new FamiliarButton(()=>FamiliarText.Get("LogClear"),()=>{log.Clear();logEnd=0;},()=>log.Count>0,"LogClear"),x+206,364,72,27);
    }
    private void TestCard(Func<FamiliarTestResult> get,string title,int y)
    {
        Label(()=>FamiliarText.Get(title),14,y,354,18,.8f);
        Label(()=>get()==null?FamiliarText.Get("NoTest"):FamiliarText.Get("TestWeapon",get().Weapon,get().Seconds),14,y+20,354,18,.74f);
        Label(()=>get()==null?"":FamiliarText.Get("TestDamage",(long)get().Dps,get().Damage,get().Taken),14,y+40,354,18,.72f);
        Label(()=>get()==null?"":FamiliarText.Get("TestTargets",string.IsNullOrEmpty(get().Target)?"—":get().Target,get().TargetDefense,get().TargetTypes)+(get().MixedWeapon?" · "+FamiliarText.Get("Mixed"):""),14,y+60,354,18,.64f);
    }
    private void BuildSources()
    {
        var data=FamiliarUIArt.Data;
        Label(()=>FamiliarText.Get("SourcesHelp"),14,45,354,30,.76f);
        // Refresh at most once per second instead of sorting the dictionary for each row.
        string[] lines=Array.Empty<string>();ulong stamp=ulong.MaxValue;
        string Row(int i){if(stamp!=Main.GameUpdateCount/60){stamp=Main.GameUpdateCount/60;lines=data.Sources.Top(8);}return i<lines.Length?lines[i]:i==0?FamiliarText.Get("NoTest"):"";}
        for(int i=0;i<8;i++){int index=i;Label(()=>Row(index),14,78+index*27,354,23,.78f);}
        Label(()=>data.Sources.WeaponSummary(Main.LocalPlayer.HeldItem),14,298,354,23,.7f);
        Label(()=>FamiliarText.Get("SourceCoverage",data.Sources.Total,data.Combat.Damage),14,326,354,19,.7f);
        Button("ResetDps",data.ResetCombat,14,348,174,20);
        Button("Back",()=>requested=Page.Analytics,194,348,174,20);
    }
    private void BuildBosses()
    {
        var bosses=FamiliarUIArt.Data.Bosses;
        FamiliarBossResult Current()=>bosses.History.Count==0?null:bosses.History[Math.Clamp(bossIndex,0,bosses.History.Count-1)];
        Label(()=>FamiliarText.Get(Main.netMode==NetmodeID.SinglePlayer?bosses.Active?"BossRecording":"BossHistoryHelp":"BossSP"),14,45,354,24,.75f);
        Add(new FamiliarButton(()=>"←",()=>bossIndex=Math.Max(0,bossIndex-1),()=>bossIndex>0),14,75,60,26);
        Label(()=>FamiliarText.Get("BossPage",bosses.History.Count==0?0:Math.Clamp(bossIndex+1,1,bosses.History.Count),bosses.History.Count),80,75,222,26);
        Add(new FamiliarButton(()=>"→",()=>bossIndex=Math.Min(bosses.History.Count-1,bossIndex+1),()=>bossIndex+1<bosses.History.Count),308,75,60,26);
        Label(()=>Current()?.Summary??FamiliarText.Get("NoTest"),14,110,354,24,.88f);
        Label(()=>Current() is {} r?FamiliarText.Get("BossDamage",r.Damage,(long)r.Dps):"",14,142,354,23);
        Label(()=>Current() is {} r?FamiliarText.Get("BossTaken",r.Taken,r.HurtHits):"",14,171,354,23);
        Label(()=>Current() is {} r?FamiliarText.Get("BossHits",r.Hits,r.Potions):"",14,200,354,23);
        Label(()=>Current() is {} r?FamiliarText.Get("BossSafe",r.SafeTicks/60f):"",14,229,354,23);
        Label(()=>Current() is {} r?FamiliarText.Get("Peak",(long)r.Peak)+" · "+FamiliarText.Get("BossMode"+r.WorldMode):"",14,253,354,18);
        Label(()=>Current() is {} r?bosses.Compare(r):"",14,274,354,24,.74f);
        Label(()=>FamiliarText.Get("BossCaution"),14,306,354,24,.66f);
        Button("Back",()=>requested=Page.Analytics,14,372,354,25);
    }
    private void BuildTestDetails()
    {
        var tests=FamiliarUIArt.Data.Tests;
        FamiliarTestResult Current()=>detailPage==0?tests.Latest:tests.Previous;
        Button("LastTest",()=>detailPage=0,14,46,174,26);
        Button("PreviousTest",()=>detailPage=1,194,46,174,26);
        Label(()=>Current()?.Summary??FamiliarText.Get("NoTest"),14,78,354,23,.8f);
        Label(()=>Current()==null?"":FamiliarText.Get("TestHits",Current().Hits,Current().Critical),14,103,354,21);
        Label(()=>FamiliarText.Get("BuildEquipment"),14,128,354,19);
        Add(new FamiliarLongText(()=>Current()?.Build.Equipment??"",.7f),14,150,354,55);
        Label(()=>FamiliarText.Get("BuildBuffs"),14,207,354,19);
        Add(new FamiliarLongText(()=>Current()?.Build.Buffs??"",.7f),14,229,354,42);
        Label(()=>Current()==null?"":FamiliarText.Get(Current().BuildChanged?"BuildChanged":"BuildUnchanged"),14,273,354,18,.72f);
        for(int i=0;i<3;i++){int index=i;Label(()=>Current() is {} r && r.Sources.Length>index?r.Sources[index]:"",14,294+index*22,354,20,.7f);}
        Button("Back",()=>requested=Page.Analytics,14,372,354,25);
    }
    private void BuildExplore()
    {
        var data=FamiliarUIArt.Data;
        Label(()=>FamiliarText.Get("LightStyleTitle"),14,47,354,22);
        for(int i=0;i<4;i++){var style=(FamiliarLightStyle)i;Add(new FamiliarButton(()=>FamiliarText.Get("Light"+style)+(data.LightStyle==style?" ✓":""),()=>data.ChangeLightStyle(style),tipKey:"Light"+style),14+(i%2)*180,73+(i/2)*32,174,27);}
        Add(new FamiliarLongText(()=>FamiliarText.Get("LightPointHint"),.78f),14,143,354,48);
        Toggle("Guidance",()=>data.Guidance,v=>data.Guidance=v,14,205,174);
        Toggle("DangerWarnings",()=>data.DangerWarnings,v=>data.DangerWarnings=v,194,205,174);
        Button("OreRulesTitle",()=>requested=Page.OreRules,14,243,354,28);
        Add(new FamiliarLongText(()=>FamiliarText.Get("OreRulesHint"),.78f),14,280,354,54);
        Button("Back",()=>requested=Page.Research,14,372,354,25);
    }
    private void BuildOreRules()
    {
        var rules=FamiliarUIArt.Data.OreRules;
        Add(new FamiliarButton(()=>FamiliarText.Get(rules.OnlyAllowed?"OreOnly":"OreSmart"),rules.ToggleOnly,tipKey:"OreMode"),14,45,354,26);
        Add(new FamiliarLongText(()=>FamiliarText.Get("OreSampleHint"),.74f),14,76,354,40);
        Add(new FamiliarButton(()=>FamiliarText.Get("OreAllow"),()=>{if(!rules.SetSample(Main.mouseItem,true))Main.NewText(FamiliarText.Get("OreRuleFailed"),Color.Salmon);},()=>FamiliarOreRules.IsSample(Main.mouseItem),tipKey:"OreAllow"),14,118,174,26);
        Add(new FamiliarButton(()=>FamiliarText.Get("OreDeny"),()=>{if(!rules.SetSample(Main.mouseItem,false))Main.NewText(FamiliarText.Get("OreRuleFailed"),Color.Salmon);},()=>FamiliarOreRules.IsSample(Main.mouseItem),tipKey:"OreDeny"),194,118,174,26);
        for(int i=0;i<6;i++)
        {
            int row=i;int Index()=>orePage*6+row;
            Label(()=>Index()<rules.Entries.Count?FamiliarOreRules.Display(rules.Entries[Index()].key)+" · "+FamiliarText.Get(rules.Entries[Index()].allow?"OreAllow":"OreDeny"):"",14,151+row*27,307,23,.78f);
            Add(new FamiliarButton(()=>"×",()=>rules.Remove(Index()),()=>Index()<rules.Entries.Count,tipKey:"OreRemove"),328,151+row*27,40,23);
        }
        Add(new FamiliarButton(()=>"←",()=>orePage=0),14,315,60,25);Label(()=>FamiliarText.Get("OrePage",orePage+1,rules.Entries.Count),80,315,222,25);Add(new FamiliarButton(()=>"→",()=>orePage=1),308,315,60,25);
        Button("ClearOreRules",()=>{rules.Clear();orePage=0;},14,342,174,25);
        Button("Back",()=>requested=Page.Explore,194,342,174,25);
    }
    private void BuildSkins()
    {
        var data=FamiliarUIArt.Data;
        FamiliarSkin Current()=>FamiliarSkins.At(skinIndex);
        Add(new FamiliarSkinPreview(Current),14,46,354,174);
        Label(()=>FamiliarText.Get(Current().NameKey),14,223,354,23,1f);
        Add(new FamiliarButton(()=>"←",()=>skinIndex=Math.Max(0,skinIndex-1),()=>skinIndex>0),14,251,60,26);
        Label(()=>FamiliarText.Get("SkinPage",skinIndex+1,FamiliarSkins.Ordered.Length),80,251,222,26);
        Add(new FamiliarButton(()=>"→",()=>skinIndex=Math.Min(FamiliarSkins.Ordered.Length-1,skinIndex+1),()=>skinIndex+1<FamiliarSkins.Ordered.Length),308,251,60,26);
        Add(new FamiliarButton(()=>FamiliarText.Get(data.SkinId==Current().Id?"SkinActive":"SkinEquip"),()=>data.SelectSkin(Current().Id),()=>data.SkinId!=Current().Id,tipKey:"SkinEquip"),14,285,354,28);
        Button("AccessoriesTitle",()=>requested=Page.Accessories,14,322,354,32);
        Button("Back",()=>requested=Page.Companion,14,372,354,25);
    }
    private void BuildCommands()
    {
        const int rows=4;
        int pages=(FamiliarHelp.Commands.Length+rows-1)/rows;
        commandPage=Math.Clamp(commandPage,0,pages-1);
        Label(()=>FamiliarText.Get("CommandPage",commandPage+1,pages),14,42,354,18,.78f);
        for(int i=0;i<rows;i++)
        {
            int row=i;int Index()=>commandPage*rows+row;
            Add(new FamiliarLongText(()=>Index()<FamiliarHelp.Commands.Length?FamiliarHelp.Commands[Index()].Syntax:"",.82f),14,63+i*69,354,29);
            Add(new FamiliarLongText(()=>Index()<FamiliarHelp.Commands.Length?FamiliarText.Get("Cmd_"+FamiliarHelp.Commands[Index()].Key):"",.74f),14,93+i*69,354,36);
        }
        Add(new FamiliarButton(()=>"←",()=>commandPage--,()=>commandPage>0),14,351,60,24);
        Button("FAQTitle",()=>requested=Page.FAQ,80,351,222,24);
        Add(new FamiliarButton(()=>"→",()=>commandPage++,()=>commandPage+1<pages),308,351,60,24);
        Button("Back",()=>requested=Page.Help,14,378,354,19);
    }
    private void BuildFAQ()
    {
        Label(()=>FamiliarText.Get("FAQChoose"),14,45,354,25,.86f);
        for(int i=0;i<FamiliarHelp.Topics.Length;i++)
        {
            int index=i;
            Add(new FamiliarButton(()=>FamiliarText.Get("FAQ_"+FamiliarHelp.Topics[index]),()=>{faqIndex=index;requested=Page.FAQTopic;},tipKey:"FaqTopic"),14+(i%2)*180,79+(i/2)*43,174,36);
        }
        Button("CommandsTitle",()=>requested=Page.Commands,14,350,354,23);
        Button("Back",()=>requested=Page.Help,14,378,354,19);
    }
    private void BuildFAQTopic()
    {
        Label(()=>FamiliarText.Get("FAQ_"+FamiliarHelp.Topics[faqIndex]),14,47,354,30,.96f);
        var text=new FamiliarPagedText(()=>FamiliarText.Get("FAQText_"+FamiliarHelp.Topics[faqIndex]),.86f,layoutScale);
        Add(text,14,86,354,219);
        Add(new FamiliarButton(()=>"←",()=>text.ChangePage(-1),()=>text.PageIndex>0),14,310,52,25);
        Add(new FamiliarLabel(()=>FamiliarText.Get("CommandPage",text.PageIndex+1,text.PageCount),.78f,true),72,310,238,25);
        Add(new FamiliarButton(()=>"→",()=>text.ChangePage(1),()=>text.PageIndex+1<text.PageCount),316,310,52,25);
        Add(new FamiliarButton(()=>FamiliarText.Get("PreviousTopic"),()=>{faqIndex--;text.Reset();},()=>faqIndex>0,tipKey:"PreviousTopic"),14,341,174,25);
        Add(new FamiliarButton(()=>FamiliarText.Get("NextTopic"),()=>{faqIndex++;text.Reset();},()=>faqIndex+1<FamiliarHelp.Topics.Length,tipKey:"NextTopic"),194,341,174,25);
        Button("FAQTitle",()=>requested=Page.FAQ,14,372,354,25);
    }
    private void BuildLoot()
    {
        var data=FamiliarUIArt.Data;var care=data.Care;
        Func<bool> sp=()=>Main.netMode==NetmodeID.SinglePlayer;
        Label(()=>FamiliarText.Get("LootModeTitle"),14,45,354,24);
        for(int i=0;i<6;i++)
        {
            var mode=(FamiliarLootMode)i;
            Add(new FamiliarButton(()=>FamiliarText.Get("Loot"+mode)+(care.LootMode==mode?" ✓":""),()=>{care.LootMode=mode;data.ActivePet?.CancelJob();},sp,tipKey:"Loot"+mode),14+(i%2)*180,76+(i/2)*34,174,29);
        }
        Toggle("DeliverToPlayer",()=>care.DeliverToPlayer,v=>care.DeliverToPlayer=v,14,183,354,sp);
        Add(new FamiliarLongText(()=>FamiliarText.Get("LootHint"),.79f),14,219,354,67);
        Label(()=>FamiliarText.Get("Cargo",care.Cargo.IsAir?"—":care.Cargo.Name+" ×"+care.Cargo.stack),14,294,354,26,.84f);
        Add(new FamiliarButton(()=>FamiliarText.Get("ClaimCargo"),()=>{if(care.Cargo.IsAir||!Main.mouseItem.IsAir)return;Main.mouseItem=care.Cargo;care.Cargo=new Item();data.ActivePet?.CancelJob();Recipe.FindRecipes();},()=>sp()&&data.ActivePet!=null&&!care.Cargo.IsAir&&Main.mouseItem.IsAir&&data.JournalOpen,tipKey:"ClaimCargo"),14,326,354,29);
        Button("Back",()=>requested=Page.Bag,14,372,354,25);
    }
    private void BuildCare()
    {
        var data=FamiliarUIArt.Data;var care=data.Care;
        Label(()=>FamiliarText.Get("PetName",data.DisplayName),14,45,354,24,.92f);
        Label(()=>FamiliarText.Get("CareMood",care.Mood(data)),14,74,354,24);
        Label(()=>FamiliarText.Get("Bond",data.Bond)+" · "+FamiliarText.Get("CareSatiety",(int)Math.Ceiling(data.FedTicks/360f)),14,101,354,22);
        Add(new FamiliarLongText(()=>FamiliarText.Get("NameHint"),.78f),14,128,354,31);
        Label(()=>FamiliarText.Get("TemperamentTitle"),14,164,354,20);
        for(int i=0;i<3;i++)
        {
            var kind=(FamiliarTemperament)i;
            Add(new FamiliarButton(()=>FamiliarText.Get("Temperament"+kind)+(care.Temperament==kind?" ✓":""),()=>care.Temperament=kind,tipKey:"Temperament"+kind),14+i*118,190,112,26);
        }
        Label(()=>FamiliarText.Get(data.IsManul?"ManulTemperamentHint":"NavCareHint"),14,223,354,26,.72f);
        Label(()=>FamiliarText.Get("FavoriteFood",care.Favorite.IsAir?Lang.GetItemNameValue(FamiliarCare.DefaultTreat(data.IsManul)):care.Favorite.Name),14,257,354,20);
        Add(new FamiliarButton(()=>FamiliarText.Get("SetFavorite"),()=>care.SetFavorite(Main.mouseItem),()=>Main.netMode==NetmodeID.SinglePlayer&&FamiliarCare.IsFood(Main.mouseItem),tipKey:"SetFavorite"),14,283,174,27);
        Button("ResetFavorite",()=>care.Favorite=new Item(),194,283,174,27);
        Add(new FamiliarButton(()=>FamiliarText.Get("Feed"),data.Feed,()=>data.CanFeed,tipKey:"Feed"),14,319,174,27);
        Button("HabitsTitle",()=>requested=Page.Habits,194,319,174,27);
        Add(new FamiliarLongText(()=>data.BagExpanded?FamiliarText.Get("FeedBonusActive",data.BagBonusTime):FamiliarText.Get(data.FedTicks>32400?"FeedTooFull":"FeedHow"),.70f),14,348,354,23);
        Button("Back",()=>requested=Page.Companion,14,372,354,25);
    }
    private void BuildHabits()
    {
        var data=FamiliarUIArt.Data;
        Toggle("HabitsEnabled",()=>data.Care.Habits,v=>{data.Care.Habits=v;data.ActivePet?.CancelJob();},14,47,354);
        Add(new FamiliarLongText(()=>FamiliarText.Get("HabitsHint"),.82f),14,83,354,86);
        Label(()=>FamiliarText.Get("RestTitle"),14,179,354,24,.94f);
        Label(()=>FamiliarText.Get(data.Habits.RestPoint.HasValue?"RestMarked":"RestNone"),14,210,354,24);
        Button("RestSet",()=>{Main.NewText(FamiliarText.Get(data.Habits.Mark(data)?"RestMarked":"RestInvalid"),Color.Wheat);},14,242,174,30);
        Button("RestClear",()=>{data.Habits.Clear();data.ActivePet?.CancelJob();},194,242,174,30);
        Add(new FamiliarLongText(()=>FamiliarText.Get("RestHint"),.8f),14,282,354,78);
        Button("Back",()=>requested=Page.Care,14,372,354,25);
    }
    private void BuildAccessories()
    {
        var data=FamiliarUIArt.Data;var care=data.Care;
        Add(new FamiliarAccessoryPreview(),14,44,354,154);
        Label(()=>FamiliarText.Get("AccessoryTitle"),14,200,354,22,.95f);
        for(int i=0;i<4;i++)
        {
            var kind=(FamiliarAccessory)i;
            string key=(data.IsWeasel?"WeaselAccessory":data.IsManul?"ManulAccessory":"Accessory")+kind;
            Add(new FamiliarButton(()=>FamiliarText.Get(key)+(data.CurrentAccessory==kind?" ✓":""),()=>data.CurrentAccessory=kind,tipKey:key),14+(i%2)*180,225+(i/2)*31,174,27);
        }
        Button("LanternRGB",()=>{colorReturn=Page.Accessories;requested=Page.LanternColor;},14,303,354,34);
        Button("Back",()=>requested=Page.Skins,14,372,354,25);
    }
    private void BuildLanternColor()
    {
        var care=FamiliarUIArt.Data.Care;
        Add(new FamiliarColorPreview(()=>care.LanternColor),14,48,354,75);
        for(int i=0;i<3;i++)
        {
            int channel=i;
            Add(new FamiliarRGBSlider(channel,()=>care.LanternColor,c=>care.LanternColor=c),14,135+i*42,354,37);
        }
        Button("LanternTintAmber",()=>care.LanternColor=FamiliarCosmetics.DefaultLantern,14,269,112,28);
        Button("LanternTintRose",()=>care.LanternColor=FamiliarCosmetics.LegacyLantern(1),132,269,112,28);
        Button("LanternTintMoon",()=>care.LanternColor=FamiliarCosmetics.LegacyLantern(2),250,269,118,28);
        Add(new FamiliarLongText(()=>FamiliarText.Get("LanternRGBHint"),.78f),14,307,354,52);
        Button("Back",()=>requested=colorReturn,14,372,354,25);
    }
    private void BuildPresets()
    {
        var data=FamiliarUIArt.Data;
        for(int i=0;i<4;i++)
        {
            var preset=(FamiliarPreset)i;
            Add(new FamiliarButton(()=>FamiliarText.Get("Preset"+preset),()=>{data.Care.Apply(data,preset);Main.NewText(FamiliarText.Get("PresetApplied",FamiliarText.Get("Preset"+preset)),Color.Wheat);},tipKey:"Preset"+preset),14,45+i*60,354,26);
            Add(new FamiliarLongText(()=>FamiliarText.Get("PresetHint"+preset),.76f),14,74+i*60,354,28);
        }
        Add(new FamiliarLongText(()=>FamiliarText.Get("PresetsHint"),.76f),14,290,354,56);
        Button("Back",()=>requested=Page.Settings,14,372,354,25);
    }
    private void Add(UIElement e,int x,int y,int w,int h){e.Left.Set(x*layoutScale,0);e.Top.Set(y*layoutScale,0);e.Width.Set(w*layoutScale,0);e.Height.Set(h*layoutScale,0);panel.Append(e);}
    private void BuildWork()
    {
        var data=FamiliarUIArt.Data;var work=data.Work;
        Func<bool> sp=()=>Main.netMode==NetmodeID.SinglePlayer;
        Func<int,bool> usable=i=>sp()&&data.ActivePet!=null&&!work.Supplies[i].IsAir&&Main.mouseItem.IsAir;
        Label(()=>FamiliarText.Get(sp()?"WorkSupplies":"Multiplayer"),14,44,354,21,.78f);
        Add(new FamiliarSlot(FamiliarWork.TorchSlot,false,true),14,73,40,40);
        Label(()=>FamiliarText.Get("WorkTorchSlot"),62,72,148,19,.78f);
        Label(()=>FamiliarText.Get("WorkTorchHint"),62,94,148,18,.64f);
        Add(new FamiliarButton(()=>FamiliarText.Get("WorkPlaceTorch")+" ["+FamiliarPlayer.TorchKeyLabel()+"]",()=>work.Arm(data,FamiliarWorkKind.Torch),()=>usable(0),"WorkPlaceTorch"),216,79,152,29);
        Add(new FamiliarSlot(FamiliarWork.SeedSlot,false,true),14,130,40,40);
        Label(()=>FamiliarText.Get("WorkSeedSlot"),62,129,148,19,.78f);
        Label(()=>FamiliarText.Get("WorkSeedHint"),62,151,148,18,.64f);
        Add(new FamiliarButton(()=>FamiliarText.Get("WorkPlant"),()=>work.Arm(data,FamiliarWorkKind.Plant),()=>usable(1),tipKey:"WorkPlant"),216,136,152,29);
        Add(new FamiliarSlot(FamiliarWork.BuildingSlot,false,true),14,187,40,40);
        Label(()=>FamiliarText.Get("WorkBuildingSlot"),62,186,148,19,.78f);
        Label(()=>FamiliarText.Get("WorkBuildingHint"),62,208,148,18,.64f);
        Add(new FamiliarButton(()=>FamiliarText.Get("WorkDeliver"),()=>work.RequestDelivery(data),()=>usable(2),tipKey:"WorkDeliver"),216,193,152,29);
        Toggle("WorkAutoTorch",()=>work.AutoTorch,v=>{work.AutoTorch=v;if(!v)data.ActivePet?.CancelJob();},14,240,354,sp);
        Button("GardenTitle",()=>requested=Page.Garden,14,275,354,28);
        Label(()=>FamiliarText.Get("WorkGuideShort"),14,307,354,28,.76f);
        Button("WorkCancel",()=>data.SetMode(FamiliarTask.Follow),14,341,174,25);
        Button("FAQTitle",()=>{faqIndex=Array.IndexOf(FamiliarHelp.Topics,"Work");requested=Page.FAQTopic;},194,341,174,25);
        Button("Back",()=>requested=Page.Companion,14,372,354,25);
    }
    private void BuildGarden()
    {
        var data=FamiliarUIArt.Data;var work=data.Work;
        Func<bool> sp=()=>Main.netMode==NetmodeID.SinglePlayer;
        Label(()=>FamiliarText.Get("GardenSection"),14,45,354,24,.9f);
        Add(new FamiliarLongText(()=>FamiliarText.Get("GardenHint"),.77f),14,73,354,62);
        Add(new FamiliarButton(()=>FamiliarText.Get("GardenMark"),()=>work.Arm(data,FamiliarWorkKind.Garden),sp,tipKey:"GardenMark"),14,140,174,28);
        Add(new FamiliarButton(()=>FamiliarText.Get("GardenClear"),work.ClearGarden,()=>sp()&&work.GardenAnchor.HasValue,tipKey:"GardenClear"),194,140,174,28);
        Toggle("GardenAuto",()=>work.AutoGarden,v=>{work.AutoGarden=v;if(!v)data.ActivePet?.CancelJob();},14,174,354,()=>sp()&&work.GardenAnchor.HasValue);
        Label(()=>work.GardenAnchor is {} a?FamiliarText.Get("GardenCoordinates",a.X,a.Y):FamiliarText.Get("GardenNoAnchor"),14,203,354,20,.75f);
        Label(()=>FamiliarText.Get("FetchSection"),14,229,354,23,.9f);
        Add(new FamiliarLongText(()=>FamiliarText.Get("FetchHint"),.76f),14,255,354,47);
        Add(new FamiliarButton(()=>FamiliarText.Get("FetchSet"),()=>{if(!work.SetFetchSample(Main.mouseItem))Main.NewText(FamiliarText.Get("WorkWrongSupply"),Color.Salmon);},sp,tipKey:"FetchSet"),14,306,174,26);
        Add(new FamiliarButton(()=>FamiliarText.Get("FetchStart"),()=>work.RequestFetch(data),()=>sp()&&!work.FetchSample.IsAir&&Main.mouseItem.IsAir,tipKey:"FetchStart"),194,306,174,26);
        Label(()=>FamiliarText.Get("FetchSample",work.FetchSample.IsAir?"—":work.FetchSample.Name),14,338,354,23,.78f);
        Button("Back",()=>requested=Page.Work,14,372,354,25);
    }
    private void Label(Func<string> text,int x,int y,int w,int h,float scale=.8f)=>Add(new FamiliarLabel(text,scale),x,y,w,h);
    private void Button(string key,Action action,int x,int y,int w,int h)=>Add(new FamiliarButton(()=>FamiliarText.Get(key),action,tipKey:key),x,y,w,h);
    private void Toggle(string key,Func<bool> get,Action<bool> set,int x,int y,int w,Func<bool> enabled=null)=>
        Add(new FamiliarButton(()=>FamiliarText.Get(key)+": "+FamiliarText.Get(get()?"On":"Off"),()=>set(!get()),enabled,key),x,y,w,26);
}
// Word wrapping plus a hover tooltip for the rest of long build snapshots.
internal sealed class FamiliarLongText : UIElement
{
    private readonly Func<string> value;private readonly float scale;
    public FamiliarLongText(Func<string> value,float scale){this.value=value;this.scale=scale;}
    protected override void DrawSelf(SpriteBatch sb)
    {
        var rect=FamiliarUIArt.Bounds(this);var font=FontAssets.MouseText.Value;
        string content=value()??"";float actual=scale*FamiliarUIArt.DrawScale;float lineHeight=Math.Max(1,font.MeasureString("Ag").Y*actual);int limit=Math.Max(1,(int)(rect.Height/lineHeight));
        var lines=new List<string>();string line="";
        foreach(string word in content.Split(' '))
        {
            string next=line.Length==0?word:line+" "+word;
            if(line.Length>0&&font.MeasureString(next).X*actual>rect.Width){lines.Add(line);line=word;}else line=next;
        }
        if(line.Length>0)lines.Add(line);
        for(int i=0;i<Math.Min(limit,lines.Count);i++)FamiliarUIArt.FitLeft(sb,lines[i]+(i==limit-1&&lines.Count>limit?" …":""),new Rectangle(rect.X,rect.Y+(int)(i*lineHeight),rect.Width,(int)lineHeight),scale);
        if(IsMouseHovering && lines.Count>limit)Main.hoverItemName=content;
    }
}
// A help topic may be longer than the journal. Keep the font readable and
// let the user turn pages instead of silently cutting off the last lines.
internal sealed class FamiliarPagedText : UIElement
{
    private readonly Func<string> value;private readonly float scale,zoom;
    private readonly List<string> lines=new();private string previous;
    private int width,height,rows=1,index;private float lineHeight;
    public FamiliarPagedText(Func<string> value,float scale,float zoom){this.value=value;this.scale=scale;this.zoom=zoom;IgnoresMouseInteraction=true;}
    public void Reset(){previous=null;index=0;}
    private void Refresh()
    {
        var bounds=FamiliarUIArt.Bounds(this);string content=value()??"";
        if(content==previous&&width==bounds.Width&&height==bounds.Height)return;
        previous=content;width=bounds.Width;height=bounds.Height;lines.Clear();
        var font=FontAssets.MouseText.Value;lineHeight=Math.Max(1,font.MeasureString("Ag").Y*scale*zoom+3*zoom);
        rows=Math.Max(1,(int)(height/lineHeight));
        foreach(string paragraph in content.Replace("\r","").Split('\n'))
        {
            string line="";
            foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                string next=line.Length==0?word:line+" "+word;
                if(line.Length>0&&font.MeasureString(next).X*scale*zoom>width-4){lines.Add(line);line=word;}else line=next;
            }
            lines.Add(line);
        }
        index=Math.Clamp(index,0,Math.Max(0,(lines.Count-1)/rows));
    }
    public int PageIndex {get{Refresh();return index;}}
    public int PageCount {get{Refresh();return Math.Max(1,(lines.Count+rows-1)/rows);}}
    public void ChangePage(int delta){index=Math.Clamp(PageIndex+delta,0,PageCount-1);}
    protected override void DrawSelf(SpriteBatch sb)
    {
        Refresh();var r=FamiliarUIArt.Bounds(this);
        for(int i=0;i<rows&&index*rows+i<lines.Count;i++)
            FamiliarUIArt.FitLeft(sb,lines[index*rows+i],new Rectangle(r.X,r.Y+(int)(i*lineHeight),r.Width,(int)lineHeight),scale);
    }
}
internal sealed class FamiliarLogRow : UIElement
{
    private readonly Func<FamiliarLogEntry?> get;private readonly int row;
    public FamiliarLogRow(Func<FamiliarLogEntry?> get,int row){this.get=get;this.row=row;}
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);var entry=get();
        if(row%2==0)FamiliarUIArt.Rect(sb,r,new Color(246,224,205));
        if(entry is not {} e)
        {
            if(row==0)FamiliarUIArt.FitLeft(sb,FamiliarText.Get("LogEmpty"),r,.72f);
            return;
        }
        string text=$"{e.Seconds/60:00}:{e.Seconds%60:00}  {e.Text}";
        Color color=e.Kind switch {FamiliarLogKind.Critical=>new Color(134,88,23),FamiliarLogKind.Hurt=>new Color(158,55,66),FamiliarLogKind.Event=>new Color(99,67,125),_=>FamiliarUIArt.Ink};
        FamiliarUIArt.FitLeft(sb,text,new Rectangle(r.X+3,r.Y,r.Width-6,r.Height),.74f,color);
        if(IsMouseHovering)FamiliarUIArt.PendingTip=text;
    }
    public override void Update(GameTime time){base.Update(time);if(IsMouseHovering)Main.LocalPlayer.mouseInterface=true;}
}
internal sealed class FamiliarSkinPreview : UIElement
{
    private readonly Func<FamiliarSkin> get;
    public FamiliarSkinPreview(Func<FamiliarSkin> get){this.get=get;}
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);FamiliarUIArt.Panel(sb,r,new Color(246,224,205));
        var skin=get();var clip=skin.Profile.Clips[global::helluvia01.Content.Pets.Core.Pose.Idle];
        string path=skin.UI("helluvia01","Portrait");
        bool portrait=ModContent.HasAsset(path);
        var tex=ModContent.Request<Texture2D>(portrait?path:skin.Profile.Path("helluvia01",global::helluvia01.Content.Pets.Core.Pose.Idle)).Value;
        var frame=portrait?tex.Bounds:clip.Frame(0);
        float scale=Math.Min((r.Width-20f)/frame.Width,(r.Height-20f)/frame.Height);
        sb.Draw(tex,r.Center.ToVector2(),frame,Color.White,0,new Vector2(frame.Width,frame.Height)/2,scale,SpriteEffects.None,0);
    }
}
internal sealed class FamiliarColorPreview : UIElement
{
    private readonly Func<Color> get;
    public FamiliarColorPreview(Func<Color> get){this.get=get;IgnoresMouseInteraction=true;}
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);var c=get();FamiliarUIArt.Panel(sb,r,new Color(43,39,45));
        int w=Math.Max(1,r.Width/3);
        FamiliarUIArt.Rect(sb,new Rectangle(r.X+6,r.Y+6,w-12,r.Height-12),c);
        FamiliarUIArt.Center(sb,$"#{c.R:X2}{c.G:X2}{c.B:X2}",new Rectangle(r.X+w,r.Y,r.Width-w,r.Height),.95f,Color.White);
    }
}
internal sealed class FamiliarRGBSlider : FamiliarHoverButton
{
    private readonly int channel;private readonly Func<Color> get;private readonly Action<Color> set;
    private bool dragging;
    public FamiliarRGBSlider(int channel,Func<Color> get,Action<Color> set){this.channel=channel;this.get=get;this.set=set;}
    protected override string Tooltip=>FamiliarText.Get("Tip_LanternRGB");
    private int Value(Color c)=>channel==0?c.R:channel==1?c.G:c.B;
    private Color With(Color c,int v)=>new Color(channel==0?v:(int)c.R,channel==1?v:(int)c.G,channel==2?v:(int)c.B);
    private Rectangle Track(Rectangle r)=>new(r.X+(int)(r.Width*.13f),r.Y+(int)(r.Height*.32f),Math.Max(1,(int)(r.Width*.72f)),Math.Max(1,(int)(r.Height*.36f)));
    private void Apply(float x)
    {var t=Track(FamiliarUIArt.Bounds(this));set(With(get(),Math.Clamp((int)Math.Round((x-t.Left)*255/Math.Max(1,t.Width-1)),0,255)));}
    public override void LeftMouseDown(UIMouseEvent evt){base.LeftMouseDown(evt);dragging=true;Apply(evt.MousePosition.X);}
    public override void OnDeactivate(){dragging=false;base.OnDeactivate();}
    public override void Update(GameTime time)
    {
        base.Update(time);if(!dragging)return;
        if(!Main.mouseLeft||!Main.hasFocus){dragging=false;return;}
        Main.LocalPlayer.mouseInterface=true;Apply(Main.MouseScreen.X);
    }
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);var t=Track(r);var c=get();int value=Value(c);
        FamiliarUIArt.Panel(sb,r,FamiliarUIArt.Muted);
        FamiliarUIArt.Center(sb,channel==0?"R":channel==1?"G":"B",new Rectangle(r.X,r.Y,t.Left-r.X,r.Height),.85f);
        FamiliarUIArt.Rect(sb,new Rectangle(t.X-1,t.Y-1,t.Width+2,t.Height+2),FamiliarUIArt.Border);
        // One gradient strip per screen pixel, at most 256 strips; reflects the other two channels.
        int steps=Math.Clamp(t.Width,1,256);
        for(int i=0;i<steps;i++)
        {
            int x0=t.X+i*t.Width/steps,x1=t.X+(i+1)*t.Width/steps;
            FamiliarUIArt.Rect(sb,new Rectangle(x0,t.Y,x1-x0,t.Height),With(c,i*255/Math.Max(1,steps-1)));
        }
        int x=t.X+(t.Width-1)*value/255;
        FamiliarUIArt.Rect(sb,new Rectangle(x-2,t.Y-3,5,t.Height+6),FamiliarUIArt.Ink);
        FamiliarUIArt.Rect(sb,new Rectangle(x-1,t.Y-2,3,t.Height+4),Color.White);
        FamiliarUIArt.Center(sb,value.ToString(),new Rectangle(t.Right+4,r.Y,Math.Max(1,r.Right-t.Right-4),r.Height),.8f);ShowTip();
    }
}
internal sealed class FamiliarAccessoryPreview : UIElement
{
    protected override void DrawSelf(SpriteBatch sb)
    {
        var r=FamiliarUIArt.Bounds(this);FamiliarUIArt.Panel(sb,r,new Color(246,224,205));
        var data=FamiliarUIArt.Data;var skin=FamiliarSkins.Resolve(data.SkinId);
        var clip=skin.Profile.Clips[global::helluvia01.Content.Pets.Core.Pose.Idle];
        var tex=ModContent.Request<Texture2D>(skin.Profile.Path("helluvia01",global::helluvia01.Content.Pets.Core.Pose.Idle)).Value;
        var frame=clip.Frame(0);float scale=Math.Min((r.Width-20f)/frame.Width,(r.Height-12f)/frame.Height);
        var origin=new Vector2(frame.Width,frame.Height)/2;var at=r.Center.ToVector2();
        sb.Draw(tex,at,frame,Color.White,0,origin,scale,SpriteEffects.None,0);
        if(data.IsWeasel)
        {
            if(FamiliarWeaselAccessories.TryGet(skin,data.CurrentAccessory,clip,frame,at,origin,new Vector2(scale),1,0f,out var jewel,out var jewelAt,out var jewelOrigin))
                sb.Draw(jewel,jewelAt,null,Color.White,0f,jewelOrigin,scale,SpriteEffects.None,0);
        }
        else
        {
            var overlay=FamiliarCosmetics.Overlay(skin,clip.Name,data.CurrentAccessory);
            if(overlay!=null)sb.Draw(overlay,at,frame,Color.White,0,origin,scale,SpriteEffects.None,0);
        }
        string lanternPath=skin.Prop("helluvia01","Lantern");
        if(!ModContent.HasAsset(lanternPath))lanternPath=FamiliarSkins.Munchkin.Prop("helluvia01","Lantern");
        var lantern=ModContent.Request<Texture2D>(lanternPath).Value;
        var lanternAt=new Vector2(r.Right-r.Width*.12f,r.Center.Y);
        float lanternScale=Math.Min(1.8f,r.Height*.3f/Math.Max(lantern.Width,lantern.Height));
        if(data.IsWeasel)FamiliarWeaselLantern.Draw(sb,lantern,lanternAt+new Vector2(0,(2-lantern.Height*.5f)*lanternScale),Color.White,data.Care.LanternColor,0,lanternScale);
        else sb.Draw(lantern,lanternAt,null,FamiliarCosmetics.LanternSprite(data.Care.LanternColor),0,new Vector2(lantern.Width,lantern.Height)/2,lanternScale,SpriteEffects.None,0);
    }
}
internal sealed class ChestState : UIState
{
    public override void OnInitialize()
    {
        var button=new FamiliarButton(()=>
        {
            var data=FamiliarUIArt.Data;
            return FamiliarText.Get(Main.netMode!=NetmodeID.SinglePlayer?"Multiplayer":data.SortingRequested?"Sorting":"SortChests");
        },()=>
        {
            var data=FamiliarUIArt.Data;
            int id=Main.LocalPlayer.chest;
            if(!FamiliarStorage.IsSpecial(id)||data.ActivePet==null||!Main.mouseItem.IsAir)return;
            data.LightMode=data.StayMode=false;data.ActivePet.CancelJob();
            data.SortAnchor=FamiliarStorage.Coordinates(id);data.SortingRequested=true;
        },()=>Main.netMode==NetmodeID.SinglePlayer && FamiliarUIArt.Data.ActivePet!=null && !FamiliarUIArt.Data.SortingRequested && Main.mouseItem.IsAir,tipKey:"SortChests");
        button.Left.Set(500,0);button.Top.Set(270,0);button.Width.Set(224,0);button.Height.Set(34,0);Append(button);
    }
}
