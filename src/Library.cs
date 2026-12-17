using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Input;

namespace EmoticonPaste
{
    /// <summary>A searchable catalog entry. Its exact Unicode text identifies it in settings.</summary>
    public class Face
    {
        public string Name { get; set; }
        public string Text { get; set; }
        public string Category { get; set; }
        public string Tags;
        public bool Saved { get; set; }
    }

    class Library
    {
        public const string All = "All Emoticons", Stars = "Favorites", History = "Recent";
        public readonly List<string> Categories = new List<string>();
        public readonly List<Face> Faces = new List<Face>();
        public readonly List<Face> Recent = new List<Face>();
        public bool AutoHide = true;
        public Key Shortcut = Key.E;

        public Library()
        {
            string category = "", tags = "";
            var unique = new HashSet<string>();
            using (var file = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Faces.tsv")))
            {
                string line;
                while ((line = file.ReadLine()) != null)
                {
                    if (line.Length == 0) continue;
                    var parts = line.Split('\t');
                    if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0]) ||
                        string.IsNullOrWhiteSpace(parts[1]))
                        throw new InvalidDataException("Expected two nonempty TSV columns in " + line);
                    if (line[0] == '#')
                    {
                        Categories.Add(category = parts[0].Substring(1));
                        tags = category + " " + parts[1];
                        continue;
                    }
                    if (category.Length == 0 || !unique.Add(parts[1]))
                        throw new InvalidDataException(line);
                    Faces.Add(new Face { Name = parts[0], Text = parts[1], Category = category,
                        Tags = parts[0] + " " + tags });
                }
            }
            // Start with a sampler, then interleave the folders for browsing.
            var order = new [] { "Sunshine", "Shrug", "Bear", "Heart eyes",
                "Table flip", "Cool shades", "Bear hug", "Flower smile",
                "Lenny face", "Crying", "Cat", "Magic",
                "Disapproval", "Hello", "Cheeky", "So happy",
                "Sleepy", "Shocked", "High five", "Blushing" };
            var featured = order.Select(n => Faces.First(f => f.Name == n)).ToList();
            var rest = Faces.Except(featured).GroupBy(f => f.Category)
                .SelectMany(g => g.Select((f,i) => new {f,i})).OrderBy(p => p.i).Select(p => p.f);
            Faces = featured.Concat(rest).ToList();
        }

        // Preserve case in faces such as :D, but match names and keywords case-insensitively.
        public List<Face> Filter(string folder, string query)
        {
            IEnumerable<Face> results = Faces;
            if (folder == History) results = Recent;
            else if (folder == Stars) results = Faces.Where(f => f.Saved);
            else if (folder != All) results = Faces.Where(f => f.Category == folder);
            query = query.Trim();
            if (query.Length > 0)
            {
                var words = query.Split(new [] {' '}, StringSplitOptions.RemoveEmptyEntries);
                results = results.Where(f => f.Text.Contains(query) ||
                    words.All(w => f.Tags.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0))
                    .OrderByDescending(f => f.Name.Equals(query, StringComparison.OrdinalIgnoreCase) || f.Text == query)
                    .ThenByDescending(f => f.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            return results.ToList();
        }

        public void Record(Face face)
        {
            Recent.Remove(face);
            Recent.Insert(0,face);
            if (Recent.Count > 40) Recent.RemoveAt(40);
        }

        public void Load(string file)
        {
            if (!File.Exists(file)) return;
            foreach (var s in File.ReadAllLines(file))
            {
                if (s == "stay") AutoHide = false;
                if (s.Length == 5 && s.StartsWith("key=") && s[4] >= 'A' && s[4] <= 'Z')
                    Shortcut = Key.A + (s[4] - 'A');
                if (s.Length < 2) continue;
                var face = Faces.FirstOrDefault(f => f.Text == s.Substring(1));
                if (face == null) continue;
                if (s[0] == '+') face.Saved = true;
                if (s[0] == '>' && !Recent.Contains(face) && Recent.Count < 40) Recent.Add(face);
            }
        }

        // Write beside the destination so a failed write leaves the previous settings intact.
        public void Save(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var lines = new List<string> { "key=" + Shortcut };
            if (!AutoHide) lines.Add("stay");
            lines.AddRange(Faces.Where(f => f.Saved).Select(f => "+" + f.Text));
            lines.AddRange(Recent.Select(f => ">" + f.Text));
            File.WriteAllLines(file + ".tmp", lines, Encoding.UTF8);
            if (File.Exists(file)) File.Replace(file + ".tmp", file, null);
            else File.Move(file + ".tmp", file);
        }
    }
}
