# Orthogonal Pinions — интеграция в `helluvia01`

Архив содержит **только новые файлы** и **не изменяет ни одного существующего файла** проекта (`helluvia01.cs` править не нужно).

## Состав архива

- `Content/Items/Accessories/OrthogonalPinions.cs` — крылья (`BaseAccessory` + `[AutoloadEquip(EquipType.Wings)]`, кастомный `TooltipProfile`, рецепт у Древнего манипулятора).
- `Content/Items/Accessories/OrthogonalPinions.png` — иконка предмета (32×32).
- `Content/Items/Accessories/OrthogonalPinions_Wings.png` — 4-кадровый спрайт-лист крыльев (40×248).
- `Content/Mechanics/Accessories/OrthogonalPinionsProfile.cs` — `record`-профиль физики и визуала (`OrthogonalFlightProfile`, `OrthogonalVisualProfile`, `OrthogonalPinionsProfile`).
- `Content/Mechanics/Accessories/OrthogonalAxisSolver.cs` — чистый 4-направленный резолвер с приоритетом последнего нажатия (Last-Pressed Axis + SOCD) и гарантированной блокировкой диагоналей.
- `Content/Mechanics/Accessories/OrthogonalPinionsPlayer.cs` — `ModPlayer` с нулевым трением, мгновенным ускорением, мёртвым зависанием без ввода, защитой от туннелирования сквозь 1-тайловые стены и совместимостью с `VectorOfPerdition`.
- `Content/Particles/EffectDrawing.OrthogonalPinions.cs` — пресет и отрисовка 90-градусного шлейфа, вспышек смены оси и ореола зависания (строго в `partial class EffectDrawing` по `AGENTS.md`).
- `Content/Particles/Accessories/OrthogonalPinionsVisualSystem.cs` — клиентский проход рендера шлейфов + `PlayerDrawLayer` подсветки крыльев.

## Быстрая настройка

Все параметры скорости, времени полёта и визуала вынесены в `OrthogonalPinionsProfile.cs`:
- `HorizontalSpeed = 24f` (~122 mph)
- `VerticalSpeed = 22f` (~112 mph)
- `FlyTimeTicks = 360` (6.0 сек; включи `InfiniteFlight: true` для бесконечного полёта без Soaring Insignia)
