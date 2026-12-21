using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CardboardXR.UI
{
    // The app's licenses, as TextMesh Pro rich text for the Licenses page: THIRD_PARTY_NOTICES.md and
    // LICENSE from the repository's root, which the build copies into Resources (LicenseFiles), so
    // the app carries the notices and license text that the Apache License asks to go with it.
    public static class LicenseText
    {
        public const string NoticesResource = "Licenses/THIRD_PARTY_NOTICES";
        public const string LicenseResource = "Licenses/LICENSE";

        // Each block is one text object on the page. A canvas mesh holds at most 65,000 vertices, four
        // a character, so the text is split into blocks well under that.
        public const int MaxBlockChars = 3000;

        // The notices, then the license, ready to show. Empty if the build didn't bundle them (a
        // build made without StereoBuilder, or the Editor before a first build).
        public static List<string> Load()
        {
            var notices = Resources.Load<TextAsset>(NoticesResource);
            var license = Resources.Load<TextAsset>(LicenseResource);
            var blocks = new List<string>();
            if (notices != null)
                blocks.AddRange(Blocks(notices.text));
            if (license != null)
            {
                blocks.Add(Heading("Apache License 2.0", 2) + "\n\n" +
                           Plain("Extruded Reality and the parts above marked Apache License 2.0 are licensed under:"));
                blocks.AddRange(Blocks(license.text));
            }
            return blocks;
        }

        // Markdown, or plain text like LICENSE, as rich-text blocks. Paragraphs are separated by blank
        // lines and their hard-wrapped lines joined, since the page wraps them to its own width.
        // "#" headings are bold and start a new block; "- " list items become bullets; `code` loses
        // its backticks. Everything else shows literally, never as a rich-text tag.
        public static List<string> Blocks(string text, int maxChars = MaxBlockChars)
        {
            var blocks = new List<string>();
            var current = new StringBuilder();
            foreach (var paragraph in Paragraphs(text))
            {
                var heading = paragraph.StartsWith("#");
                var rendered = Render(paragraph);
                if (current.Length > 0 && (heading || current.Length + rendered.Length > maxChars))
                {
                    blocks.Add(current.ToString());
                    current.Clear();
                }
                if (current.Length > 0)
                    current.Append("\n\n");
                current.Append(rendered);
            }
            if (current.Length > 0)
                blocks.Add(current.ToString());
            return blocks;
        }

        static IEnumerable<string> Paragraphs(string text)
        {
            if (string.IsNullOrEmpty(text))
                yield break;
            foreach (var paragraph in Regex.Split(text.Replace("\r\n", "\n"), @"\n[ \t]*\n"))
            {
                var trimmed = paragraph.Trim();
                if (trimmed.Length > 0)
                    yield return trimmed;
            }
        }

        static string Render(string paragraph)
        {
            var lines = paragraph.Split('\n');
            var first = lines[0].Trim();
            if (first.StartsWith("#"))
            {
                var level = 0;
                while (level < first.Length && first[level] == '#')
                    level++;
                var words = new StringBuilder(first.Substring(level).Trim());
                for (var i = 1; i < lines.Length; i++)
                    words.Append(' ').Append(lines[i].Trim());
                return Heading(words.ToString(), level);
            }

            // List items start with "- " or "* "; any other line continues the item or sentence before.
            var items = new List<(bool bullet, StringBuilder text)>();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.StartsWith("- ") || line.StartsWith("* "))
                    items.Add((true, new StringBuilder(line.Substring(2).Trim())));
                else if (items.Count == 0)
                    items.Add((false, new StringBuilder(line)));
                else
                    items[items.Count - 1].text.Append(' ').Append(line);
            }
            var result = new StringBuilder();
            foreach (var (bullet, words) in items)
            {
                if (result.Length > 0)
                    result.Append('\n');
                if (bullet)
                    result.Append("• ");
                result.Append(Plain(words.ToString()));
            }
            return result.ToString();
        }

        static string Heading(string text, int level) =>
            $"<b><size={(level <= 1 ? 140 : 120)}%>{Plain(text)}</size></b>";

        // Literal text: noparse keeps a "<" in it from being read as a tag.
        static string Plain(string text) => "<noparse>" + text.Replace("`", "") + "</noparse>";
    }
}
