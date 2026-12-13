#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks;

public static class HelluviaGlyphCipher
{
    private static readonly Dictionary<char, string> GlyphMap = new()
    {
        // Гласные — руны и астральные знаки
        ['a'] = "ᚨ",
        ['e'] = "ᛟ",
        ['i'] = "ᛁ",
        ['o'] = "ᛇ",
        ['u'] = "ᚢ",
        ['y'] = "ᛉ",

        // Согласные — оккультные, алхимические и сигильные глифы
        ['b'] = "⚶",
        ['c'] = "☾",
        ['d'] = "▽",
        ['f'] = "⛧",
        ['g'] = "☿",
        ['h'] = "✦",
        ['j'] = "⚷",
        ['k'] = "☥",
        ['l'] = "⚚",
        ['m'] = "⛥",
        ['n'] = "⚢",
        ['p'] = "⚥",
        ['q'] = "⚯",
        ['r'] = "☽",
        ['s'] = "⚡",
        ['t'] = "✝",
        ['v'] = "▼",
        ['w'] = "⚳",
        ['x'] = "✣",
        ['z'] = "◈"
    };

    /// <summary>
    /// Возвращает true, если игрок уже скрепил хотя бы один пакт (тогда язык переводится на английский).
    /// </summary>
    public static bool HasBoundFirstPact(Player player)
    {
        if (player == null || !player.active)
            return false;

        // Подставьте сюда реальную проверку привязанных пактов игрока из вашей системы:
        // Например: player.GetModPlayer<CovenantPlayer>().BoundPerkCount > 0
        IReadOnlyList<PerkDefinition> all = PerkRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].IsUnlocked(player))
                return true;
        }

        return false;
    }

    /// Если первый пакт ещё не получен — переводит текст в оккультные глифы, сохраняя цветовые теги Terraria.
    /// После получения первого пакта возвращает оригинальный английский текст.
    public static string FormatForPlayer(Player player, string englishText)
    {
        if (string.IsNullOrEmpty(englishText) || HasBoundFirstPact(player))
            return englishText;

        return EncodeToGlyphs(englishText);
    }

    public static string EncodeToGlyphs(string text)
    {
        var sb = new StringBuilder(text.Length * 2);
        int i = 0;

        while (i < text.Length)
        {
            // Не шифруем цветовые теги Terraria вида [c/RRGGBB: и закрывающую ]
            if (text[i] == '[' && i + 9 < text.Length && text[i + 1] == 'c' && text[i + 2] == '/')
            {
                int closeTagIndex = text.IndexOf(']', i);
                if (closeTagIndex != -1)
                {
                    sb.Append(text, i, closeTagIndex - i + 1);
                    i = closeTagIndex + 1;
                    continue;
                }
            }

            if (text[i] == ']')
            {
                sb.Append(']');
                i++;
                continue;
            }

            char ch = text[i];
            if (ch == '\n' || ch == '\r' || ch == ' ')
            {
                sb.Append(ch);
            }
            else if (char.IsLetter(ch))
            {
                char lower = char.ToLowerInvariant(ch);
                if (GlyphMap.TryGetValue(lower, out string? glyph))
                    sb.Append(glyph);
                else
                    sb.Append('⛧');
            }
            else if (ch is '.' or ',' or '!' or '?' or ':' or ';' or '-')
            {
                // Заменяем знаки на более «ритуальные» или оставляем как есть
                sb.Append(ch == '.' ? '·' : ch);
            }
            else
            {
                sb.Append(ch);
            }

            i++;
        }

        return sb.ToString();
    }
}