// Draws the website's pictures with the app's own art code, so the site always matches the app.
// Run it through tools/export-site.sh.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ChonkingCursorApp
{
    static class Export
    {
        const float Scale = 2.5f;
        const int Columns = 8;

        class Move
        {
            public Pose Pose; public int Frames; public double Step; // Time between frames, in the pose's own seconds.
            public double LoopFrom;                                  // Where a repeating move starts again; -1 plays once.
            public Move(Pose pose, int frames, double step, double loopFrom) { Pose = pose; Frames = frames; Step = step; LoopFrom = loopFrom; }
        }

        static Move Timed(Pose pose, double seconds, double fps, double loopFrom)
        {
            return new Move(pose, (int)Math.Round(seconds * fps), 1 / fps, loopFrom);
        }

        static List<Move> Moves()
        {
            const double cycle = 2 * Math.PI / 11; // One full stride.
            return new List<Move> {
                new Move(Pose.Walk, 12, cycle / 12, 0),
                new Move(Pose.Run, 12, cycle / 12, 0),
                Timed(Pose.Stand, 3.5, 6, 0),                // One blink.
                Timed(Pose.Sit, 3.875, 8, 0.375),            // Settles, then repeats one blink.
                Timed(Pose.Lie, 1.0, 10, -1),
                Timed(Pose.Sleep, 7.0, 6, 1.0 / 3),          // Repeats three rounds of Zzz.
                Timed(Pose.Pounce, 0.9, 20, -1),
                Timed(Pose.Dizzy, 3.2, 10, -1),
                Timed(Pose.Roll, CatArt.RollSeconds, 12, -1),
                Timed(Pose.Meow, 1.0, 12, -1),
                Timed(Pose.Lick, 3.5, 8, -1),
                Timed(Pose.Scratch, 2.6, 10, -1),
                Timed(Pose.Play, 4.5, 8, -1),
                Timed(Pose.Knock, 4.2, 8, -1),
                Timed(Pose.Stretch, 2.4, 8, -1)
            };
        }

        static string Slug(string name) { return Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'); }

        static string Number(double value) { return value.ToString("0.#####", CultureInfo.InvariantCulture); }

        static void Sheet(string path, Coat coat, Move move, bool faceLeft)
        {
            int w = (int)(CatArt.W * Scale), h = (int)(CatArt.H * Scale);
            using (var sheet = new Bitmap(w * Columns, h * ((move.Frames + Columns - 1) / Columns), PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(sheet))
                    for (int i = 0; i < move.Frames; i++)
                        using (var bmp = CatArt.Render(move.Pose, i * move.Step, coat, Scale, faceLeft))
                            g.DrawImage(bmp, i % Columns * w, i / Columns * h, w, h);
                sheet.Save(path, ImageFormat.Png);
            }
        }

        static void Window(string path, Settings settings)
        {
            Action nothing = delegate { };
            using (var window = new ManagerForm(settings, () => false, nothing, nothing, nothing, nothing, nothing, nothing))
            {
                window.StartPosition = FormStartPosition.Manual;
                window.Location = new Point(-4000, -4000);
                window.ShowInTaskbar = false;
                window.Show();
                Application.DoEvents();
                using (var picture = new Bitmap(window.Width, window.Height))
                {
                    window.DrawToBitmap(picture, new Rectangle(0, 0, window.Width, window.Height));
                    // Only the inside of the window: the site draws its own frame.
                    var corner = window.PointToScreen(Point.Empty);
                    var inside = new Rectangle(corner.X - window.Left, corner.Y - window.Top, window.ClientSize.Width, window.ClientSize.Height);
                    using (var cut = picture.Clone(inside, picture.PixelFormat)) cut.Save(path, ImageFormat.Png);
                }
            }
        }

        [STAThread]
        static void Main(string[] args)
        {
            string folder = args[0];
            Directory.CreateDirectory(Path.Combine(folder, "img"));
            Directory.CreateDirectory(Path.Combine(folder, "sounds"));
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            CatArt.Sticker = true;

            var moves = Moves();
            var json = new StringBuilder();
            json.Append("window.SITE = {\n");
            json.AppendFormat("  frame: [{0}, {1}], columns: {2},\n", (int)(CatArt.W * Scale), (int)(CatArt.H * Scale), Columns);
            json.Append("  moves: {\n" + string.Join(",\n", moves.Select(m => string.Format("    {0}: {{ frames: {1}, step: {2}, loop: {3} }}",
                m.Pose.ToString().ToLowerInvariant(), m.Frames, Number(m.Step), Number(m.LoopFrom)))) + "\n  },\n");

            var pets = new List<string>();
            foreach (var name in Coat.Menu.Concat(Coat.DogMenu))
            {
                var coat = Coat.All.First(c => c.Name == name);
                string slug = Slug(name), dir = Path.Combine(folder, "pets", slug);
                Directory.CreateDirectory(dir);
                foreach (var move in moves)
                {
                    string pose = move.Pose.ToString().ToLowerInvariant();
                    Sheet(Path.Combine(dir, pose + ".png"), coat, move, false);
                    // Words must not be mirrored, and a pet with a missing foot looks different from each side.
                    if (coat.NoLeftBackFoot || move.Pose == Pose.Sleep || move.Pose == Pose.Meow)
                        Sheet(Path.Combine(dir, pose + "-left.png"), coat, move, true);
                }
                using (var thumb = CatArt.Render(Pose.Sit, 0.8, coat, 2f, false))
                    thumb.Save(Path.Combine(dir, "thumb.png"), ImageFormat.Png);
                pets.Add(string.Format("    {{ name: \"{0}\", slug: \"{1}\", dog: {2}, sound: \"{3}\", noTap: {4}, bothSides: {5} }}",
                    name, slug, coat.Dog ? "true" : "false", coat.Dog ? coat.Sound : "meow",
                    coat.NoTap ? "true" : "false", coat.NoLeftBackFoot ? "true" : "false"));
                Console.WriteLine(name);
            }
            json.Append("  pets: [\n" + string.Join(",\n", pets) + "\n  ]\n};\n");
            File.WriteAllText(Path.Combine(folder, "pets.js"), json.ToString());

            foreach (int size in new[] { 32, 48, 128 })
            {
                using (var bmp = CatArt.Catnip(size)) bmp.Save(Path.Combine(folder, "img", "catnip-" + size + ".png"), ImageFormat.Png);
                using (var bmp = CatArt.Bone(size)) bmp.Save(Path.Combine(folder, "img", "bone-" + size + ".png"), ImageFormat.Png);
            }

            var orange = Coat.All.First(c => c.Name == "Orange tabby");
            using (var bmp = CatArt.Render(Pose.Sit, 0.8, orange, Scale, false)) bmp.Save(Path.Combine(folder, "img", "border-on.png"), ImageFormat.Png);
            CatArt.Sticker = false;
            using (var bmp = CatArt.Render(Pose.Sit, 0.8, orange, Scale, false)) bmp.Save(Path.Combine(folder, "img", "border-off.png"), ImageFormat.Png);
            CatArt.Sticker = true;

            // The meow is made by the app itself; the barks are the recordings in the sounds folder.
            var samples = (short[])typeof(Voice).GetMethod("MeowSamples", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            int rate = (int)typeof(Voice).GetField("Rate", BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue();
            using (var w = new BinaryWriter(File.Create(Path.Combine(folder, "sounds", "meow.wav"))))
            {
                w.Write("RIFF".ToCharArray()); w.Write(36 + samples.Length * 2); w.Write("WAVEfmt ".ToCharArray());
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2);
                w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(samples.Length * 2);
                foreach (short sample in samples) w.Write(sample);
            }

            var settings = new Settings { Coat = Array.FindIndex(Coat.All, c => c.Name == "Orange tabby"), Sound = false, Catnip = true };
            Window(Path.Combine(folder, "img", "manager-cats.png"), settings);
            settings.Coat = Array.FindIndex(Coat.All, c => c.Name == "Shiba Inu");
            Window(Path.Combine(folder, "img", "manager-dogs.png"), settings);
        }
    }
}
