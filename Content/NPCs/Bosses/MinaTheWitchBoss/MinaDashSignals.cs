#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

// Look up members once on the local player. Never infer a dash from velocity alone.
public sealed partial class MinaDashPlayer
{
    private sealed class Signal
    {
        public required ModPlayer Owner;
        public required MemberInfo Member;
        public bool Timer, NegativeDelay;
        public bool Previous;
        public bool Failed;

        public bool Started(Vector2 velocity, Vector2 previous)
        {
            if (Failed) return false;
            try
            {
                object? value = Member is FieldInfo field ? field.GetValue(Owner) :
                    ((PropertyInfo)Member).GetValue(Owner);
                bool active = value switch
                {
                    bool flag => flag,
                    int ticks => NegativeDelay ? ticks < 0 : ticks > 0,
                    float time => time > 0f,
                    short frames => frames > 0,
                    Enum state => state.ToString().ToLowerInvariant() is "dashing" or "dash" or "dashactive" or "dodgeroll" or "dodgerolling",
                    null => false,
                    _ => value.GetType().Namespace == "StarlightRiver.Content.Abilities.ForbiddenWinds" &&
                         (value.GetType().Name is "Dash" or "StellarRush" || value.GetType().BaseType?.Name == "Dash")
                };
                bool edge = active && !Previous;
                Previous = active;
                // Ambiguous timers are accepted only alongside an actual movement impulse.
                return edge && (!Timer || (velocity.LengthSquared() >= 64f &&
                    Vector2.DistanceSquared(velocity, previous) >= 9f));
            }
            catch (Exception ex)
            {
                Failed = true;
                Owner.Mod.Logger.Warn($"Mina skipped {Owner.Name}.{Member.Name}: {ex.GetBaseException().Message}");
                return false;
            }
        }
    }

    private List<Signal>? _signals;
    private Vector2 _previousVelocity;
    private bool _vector, _reported;
    private ulong _lastNotice;

    internal void ReportDash() => _reported = true;

    private List<Signal> Discover()
    {
        List<Signal> result = new();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (ModPlayer component in Player.ModPlayers)
        {
            if (component.Mod == Mod) continue;
            Type type = component.GetType();
            foreach (MemberInfo member in type.GetMembers(flags))
            {
                Type valueType;
                if (member is FieldInfo f && !f.IsInitOnly) valueType = f.FieldType;
                else if (member is PropertyInfo p && p.GetMethod is { IsPublic: true } &&
                    p.GetIndexParameters().Length == 0) valueType = p.PropertyType;
                else continue;
                string key = member.Name.Replace("_", "").ToLowerInvariant();
                if (type.FullName == "StarlightRiver.Content.Abilities.AbilityHandler" && member.Name == "ActiveAbility")
                {
                    result.Add(new Signal { Owner = component, Member = member });
                    continue;
                }
                if (valueType.IsEnum && (key is "dashstate" or "currentdashstate" or "movementstate"))
                {
                    result.Add(new Signal { Owner = component, Member = member });
                    continue;
                }
                if (key == "dashdelay" && valueType == typeof(int))
                {
                    result.Add(new Signal { Owner = component, Member = member, NegativeDelay = true, Timer = true });
                    continue;
                }
                // These are active-frame countdowns, not a dash cooldown or a double-tap timer.
                bool knownTimer = key == "dashtimer" && (type.FullName is
                    "CalamityOverhaul.Content.Items.Accessories.NinjaCthulsparkPlayer" or
                    "CalamityOverhaul.Content.Items.Accessories.EmblemOfDreadPlayer" or
                    "Coralite.Content.ModPlayers.CoralitePlayer" or "Redemption.Globals.Players.AbilityPlayer");
                bool flag = valueType == typeof(bool) &&
                    (key == "isdodging" && type.FullName == "TerrariaOverhaul.Common.Dodgerolls.PlayerDodgerolls" ||
                     key is "isindash" or "isinadashstate" or "dashactive" or "dashstarted" or
                        "speedblasterdashstarted" or "dashinprogress" or "dashrunning" or
                        "isdodgerolling" or "dodgerolling" or "isrollingdash" ||
                     key.EndsWith("dashing", StringComparison.Ordinal) && !key.StartsWith("not", StringComparison.Ordinal) &&
                        !key.StartsWith("was", StringComparison.Ordinal) &&
                        !key.StartsWith("can", StringComparison.Ordinal) &&
                        !key.StartsWith("while", StringComparison.Ordinal) && !key.Contains("ignore") && !key.Contains("disable") ||
                     key.EndsWith("dashactive", StringComparison.Ordinal));
                bool timer = (valueType == typeof(int) || valueType == typeof(float) || valueType == typeof(short)) &&
                    (key.EndsWith("dashtimer", StringComparison.Ordinal) || key.EndsWith("dashingtimer", StringComparison.Ordinal) ||
                     key.EndsWith("dashticksleft", StringComparison.Ordinal) || key.EndsWith("dashframesleft", StringComparison.Ordinal) ||
                     key is "dashtime" or "dashticks" or "dashframes" or "dashingtime") &&
                    !key.Contains("cooldown") && !key.Contains("delay") && !key.StartsWith("max");
                if (flag || timer) result.Add(new Signal { Owner = component, Member = member, Timer = timer && !knownTimer });
            }
        }
        return result;
    }

    private bool DashEdge()
    {
        bool active = Player.dashDelay < 0 || Player.eocDash > 0;
        bool vector = Player.GetModPlayer<VectorOfPerditionPlayer>().IsDashing;
        bool started = _reported || active && !_dashing || vector && !_vector;
        _reported = false;
        _dashing = active;
        _vector = vector;
        if (MinaScenePass.IsBossFightActive)
        {
            _signals ??= Discover();
            foreach (Signal s in _signals)
                started |= s.Started(Player.velocity, _previousVelocity);
        }
        else started = false;
        _previousVelocity = Player.velocity;
        if (!started || (_lastNotice != 0 && Main.GameUpdateCount - _lastNotice <= 3)) return false;
        _lastNotice = Main.GameUpdateCount;
        return true;
    }
}
