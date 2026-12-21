# Безопасная интеграция системы Праведности и отряда Инквизиции

Архив содержит **только новые файлы** — он не перезаписывает твои локальные правки в `helluvia01.cs`, `PerkDefinition.cs` или боссе.

После распаковки добавь всего **2 точечных хука** в существующие файлы:

## 1. `helluvia01.cs`

1. Добавь `using helluvia01.Content.Mechanics.Righteousness;` в верх файла.
2. В `enum ModPacketType : byte` добавь два новых пакета:
```csharp
Righteousness = 11,
AzureAmbush = 12
```
3. В `HandlePacket(BinaryReader reader, int whoAmI)` добавь два кейса в `switch (packetType)`:
```csharp
case ModPacketType.Righteousness:
    RighteousnessPackets.Receive(reader, whoAmI);
    break;

case ModPacketType.AzureAmbush:
    AzureAmbushPackets.Receive(reader);
    break;
```

## 2. `Content/Mechanics/Perks/PerkDefinition.cs`

1. Добавь `using helluvia01.Content.Mechanics.Righteousness;` в верх файла.
2. Внутрь `public abstract class PerkDefinition` добавь:
```csharp
public virtual float BaseRighteousnessDelta => RighteousnessConfig.GetDefaultPerkDelta(Rarity);

public virtual float GetRighteousnessDelta(Player player, int stacks)
{
    if (stacks <= 0 || BaseRighteousnessDelta == 0f)
        return 0f;

    float scaled = BaseRighteousnessDelta * (1f + 0.5f * (stacks - 1));
    return scaled < 0f
        ? -PerkStatPipeline.ResolveDownside(player, Name, "CorruptionDrift", -scaled)
        : PerkStatPipeline.Resolve(player, Name, "RighteousnessDrift", scaled);
}
```
3. В `PerkPlayer.PostUpdate()` перед `totalDistortion.SubmitTo(Player.MountedCenter);` добавь:
```csharp
if (Player.TryGetModPlayer(out RighteousnessPlayer rp) && rp.DistortionMultiplier < 0.999f)
    totalDistortion = totalDistortion.Scale(rp.DistortionMultiplier);
```
