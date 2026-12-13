using Terraria;
using Terraria.GameInput;
using Terraria.ID;

namespace helluvia01.Content.Pets.Familiar;

internal static class FamiliarActivity
{
    public static bool WorldInput=>Main.hasFocus&&!Main.gameMenu&&!Main.mapFullscreen&&!Main.ingameOptionsWindow&&!Main.inFancyUI&&
        !Main.blockInput&&!Main.drawingPlayerChat&&!Main.editChest&&!Main.editSign&&!PlayerInput.WritingText&&!PlayerInput.CurrentlyRebinding;
    public static bool MayWork(FamiliarPlayer data,bool boss)=>Main.netMode==NetmodeID.SinglePlayer&&data.Player.whoAmI==Main.myPlayer&&
        !data.Player.dead&&!boss&&!data.Bosses.Active&&WorldInput;
    public static bool MayAuto(FamiliarPlayer data,FamiliarPet pet)=>MayWork(data,pet.Brain.BossActive)&&pet.MemeTicks==0&&
        !data.LightMode&&!data.StayMode&&!data.SortingRequested&&data.Work.Pending==FamiliarWorkKind.None&&data.Work.Aim==FamiliarWorkKind.None&&
        Main.GameUpdateCount>=data.ManualPauseUntil&&data.Care.Autonomy>0&&!Main.playerInventory&&!data.JournalOpen&&data.Player.chest==-1&&Main.mouseItem.IsAir;
}
