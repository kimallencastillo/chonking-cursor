// Chonking Cursor - a little desktop cat, or dog, that follows your mouse.
// Original art (drawn in code) and sound (synthesized). Compiles with the C# compiler built into Windows.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Chonking Cursor")]
[assembly: System.Reflection.AssemblyProduct("Chonking Cursor")]
[assembly: System.Reflection.AssemblyDescription("A desktop cat or dog that follows your mouse")]
[assembly: System.Reflection.AssemblyCompany("Allen")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 Allen, MIT License")]
[assembly: System.Reflection.AssemblyVersion("1.4.0.0")]

namespace ChonkingCursorApp
{
    enum Pose { Stand, Sit, Walk, Run, Pounce, Dizzy, Lie, Sleep, Roll, Meow, Lick, Scratch, Play, Knock, Stretch }

    // Notices when the mouse is being moved round in circles.
    class Spin
    {
        double turn, heading, still;
        bool moving;

        public bool Update(double dt, double dx, double dy, double k)
        {
            turn *= Math.Exp(-dt * 0.3); // Slow or old turning fades away.
            double step = Math.Sqrt(dx * dx + dy * dy) / k;
            if (step < 4)
            {
                still += dt;
                if (still > 0.25) { turn = 0; moving = false; }
                return false;
            }
            still = 0;
            double now = Math.Atan2(dy, dx);
            if (moving)
            {
                double delta = Math.IEEERemainder(now - heading, 2 * Math.PI);
                // A sharp reversal is a zigzag, not part of a circle.
                if (Math.Abs(delta) < 2.4) turn += delta; else turn = 0;
            }
            heading = now;
            moving = true;
            if (Math.Abs(turn) < 3.4 * Math.PI) return false; // About two laps.
            turn = 0;
            return true;
        }
    }

    // Decides between walking and running from how fast the mouse is moving.
    class Gait
    {
        public double MouseSpeed; // Smoothed, in pixels per second at 100% display scaling.
        public bool Running;

        public void Update(double dt, double mouseMoved, double dist, double k)
        {
            MouseSpeed += (mouseMoved / k / Math.Max(dt, 0.001) - MouseSpeed) * Math.Min(1, dt * 8);
            // Two different limits, so the cat does not flicker between the gaits.
            if (MouseSpeed > 700 || dist > 420 * k) Running = true;
            else if (MouseSpeed < 350 && dist < 120 * k) Running = false;
        }

        // How fast the cat moves, in screen pixels per second.
        public double Speed(double dist, double k, double size)
        {
            double d = dist / k;
            double speed = Running ? Math.Min(1600, 450 + d * 4) : Math.Min(700, 40 + d * 4);
            return speed * k * Math.Sqrt(size / 1.5);
        }
    }

    enum Pattern { Solid, Points, Bicolor, Calico, Spots, Stripes, Wrinkles, Saddle, Mask, Torbie, Smoky }
    enum Ears { Normal, Small, Folded, Big, Floppy }
    enum Tuft { None, Bow, Curls, Mane, Shaggy } // A dog's extra fur: a topknot and bow, curls, a mane, or a long shaggy coat.

    class Coat
    {
        public string Name; public Color Fur, Dark, Belly, Eye;
        public Pattern Pattern; public Ears Ears; public float Fluff; // Extra fur width on long-haired cats.
        public bool Dog;
        public string Sound;                              // A dog's recording, one per breed.
        // The rest is what tells one breed of dog from another.
        public float Snout = 1, EarDrop = 1, EyeSize = 1; // Length of muzzle and floppy ears, size of eyes.
        public Color Nose = Color.FromArgb(255, 30, 20, 18);
        public Tuft Tuft;
        public bool Brows;                                // Pale dots over the eyes.
        public bool NoLeftBackFoot;                       // That leg ends in a stump.
        static Color Hex(int rgb) { return Color.FromArgb(unchecked((int)0xFF000000) | rgb); }
        public Coat(string name, int fur, int dark, int belly, Pattern pattern = Pattern.Solid, int eye = 0xFFD246, Ears ears = Ears.Normal, float fluff = 0, bool dog = false)
        {
            Name = name;
            Fur = Hex(fur); Dark = Hex(dark); Belly = Hex(belly); Eye = Hex(eye);
            Pattern = pattern; Ears = ears; Fluff = fluff; Dog = dog;
        }
        // The saved setting is a position in this list, so new cats and dogs go at the end.
        public static readonly Coat[] All = {
            new Coat("Orange tabby",      0xF29A38, 0xC96F1C, 0xFFE4BC),
            new Coat("Black",             0x101012, 0x000000, 0x5C5C66),
            new Coat("White",             0xF7F5F0, 0xD6D0C6, 0xFFFFFF),
            new Coat("Gray",              0x9AA3AF, 0x6B7482, 0xD9DEE5),
            new Coat("Siamese",           0xEADBC2, 0x5A3B2E, 0xF8EEDC, Pattern.Points, 0x58B7F0),
            new Coat("Pink",              0xF6A6C1, 0xDB6F95, 0xFFE0EA),
            new Coat("Calico",            0xFBF6EE, 0xCFC3B2, 0xFFFFFF, Pattern.Calico),
            new Coat("Scottish Fold",     0xCDB597, 0x93795C, 0xF7EEDF, Pattern.Stripes, 0xF0A030, Ears.Folded),
            new Coat("Sphynx",            0xE8BBAA, 0xB57F70, 0xF6D6CB, Pattern.Wrinkles, 0x8FD0EE, Ears.Big),
            new Coat("Bengal",            0xE0A045, 0x5B3318, 0xF8DDAA, Pattern.Spots, 0xB4DA5A),
            new Coat("Persian",           0xF1DAB2, 0xC3A477, 0xFCF1DC, Pattern.Solid, 0xE8862A, Ears.Small, 3.2f),
            new Coat("British Shorthair", 0x8290A8, 0x56627A, 0xB9C3D4, Pattern.Solid, 0xF59A2C, Ears.Small, 1.8f),
            new Coat("Orange & white",    0xF29A38, 0xC96F1C, 0xFFF6EC, Pattern.Bicolor),
            new Coat("Askal (puspin)",    0xB0875C, 0x4F3622, 0xFFF4E4, Pattern.Stripes, 0xC8D850),
            new Coat("Askal (aspin)",     0xC8915A, 0x7A4E2A, 0xFFF4E4, Pattern.Bicolor, 0x8A5524, dog: true) { Sound = "askal" },
            new Coat("Golden Retriever",  0xE9B45C, 0xC0832F, 0xF8DDA6, Pattern.Solid, 0x7A4A20, Ears.Floppy, 1.8f, true) { Sound = "golden" },
            new Coat("Beagle",            0xCD8A45, 0x8A5128, 0xFFF8EE, Pattern.Saddle, 0x7A4A20, Ears.Floppy, dog: true) { Sound = "beagle" },
            new Coat("Shiba Inu",         0xE58B38, 0xB35F1D, 0xFFF0D8, Pattern.Bicolor, 0x6B3F1C, dog: true) { Sound = "shiba", Brows = true },
            new Coat("Husky",             0x6E7787, 0x454C5A, 0xF6F7F9, Pattern.Bicolor, 0x6FC3F0, dog: true) { Sound = "husky", Brows = true },
            new Coat("Dalmatian",         0xF7F5F0, 0x26242A, 0xFFFFFF, Pattern.Spots, 0x8A5524, Ears.Floppy, dog: true) { Sound = "dalmatian" },
            new Coat("Black Lab",         0x26262B, 0x0E0E11, 0x44444C, Pattern.Solid, 0xC98A3A, Ears.Floppy, dog: true) { Sound = "labrador" },
            new Coat("Shih Tzu Two-tone",   0x8C5543, 0x673729, 0xF6E9DC, Pattern.Bicolor, 0xC08A45, Ears.Floppy, 2.4f, true) { Sound = "shihtzu", Snout = 0.2f, EarDrop = 1.15f, Tuft = Tuft.Bow, Nose = Hex(0x8A4B3A) },
            new Coat("Shih Tzu Gold",     0xE0A85C, 0xB57834, 0xFFF6EA, Pattern.Bicolor, 0x6B3F1C, Ears.Floppy, 2.4f, true) { Sound = "shihtzu", Snout = 0.2f, EarDrop = 1.15f, Tuft = Tuft.Bow },
            new Coat("Shih Tzu Black",    0x29272D, 0x121115, 0xFAF8F5, Pattern.Bicolor, 0x8A5A2E, Ears.Floppy, 2.4f, true) { Sound = "shihtzu", Snout = 0.2f, EarDrop = 1.15f, Tuft = Tuft.Bow },
            new Coat("Pomeranian",        0xF0A04A, 0xC97522, 0xFFE9C9, Pattern.Solid, 0x5A3418, Ears.Small, 3.6f, true) { Sound = "pomeranian", Snout = 0.35f, Tuft = Tuft.Mane },
            new Coat("Pug",               0xE3BE8A, 0x46342C, 0xF4DFC0, Pattern.Mask, 0x6B3F1C, Ears.Floppy, dog: true) { Sound = "pug", Snout = 0, EarDrop = 0.6f, EyeSize = 1.2f },
            new Coat("Poodle",            0xE2A66F, 0xC4824C, 0xF4CBA0, Pattern.Solid, 0x5A3418, Ears.Floppy, 1.2f, true) { Sound = "poodle", Tuft = Tuft.Curls },
            new Coat("Chihuahua",         0xD9A066, 0x9A6436, 0xFFF1DE, Pattern.Bicolor, 0x5A3418, Ears.Big, dog: true) { Sound = "chihuahua", Snout = 0.55f, EyeSize = 1.3f },
            new Coat("Shih Tzu Chocoliver", 0x7A533A, 0x4A2D1E, 0xB38457, Pattern.Solid, 0x35190F, Ears.Floppy, 2.4f, true) { Sound = "shihtzu", Snout = 0.2f, EarDrop = 1f, EyeSize = 1.2f, Tuft = Tuft.Shaggy, Nose = Hex(0xAD6B5C) },
            new Coat("Sadgorl (Putol)",   0x9A7B5C, 0x412E1E, 0xF6ECDD, Pattern.Torbie, 0xC2CA52) { EyeSize = 1.15f, Nose = Hex(0xD98672), NoLeftBackFoot = true },
            new Coat("Nyetnyet (Liit)",   0x7C746A, 0x2A2521, 0xD6CEC0, Pattern.Smoky, 0xC4B44C, Ears.Big) { EyeSize = 1.2f, Nose = Hex(0x1C1818) }
        };
        // The order they are listed in the menu.
        public static readonly string[] Menu = {
            "Sadgorl (Putol)", "Nyetnyet (Liit)", "Orange tabby", "Orange & white", "Calico", "Black", "White", "Gray", "Siamese", "British Shorthair",
            "Persian", "Scottish Fold", "Bengal", "Sphynx", "Askal (puspin)", "Pink"
        };
        public static readonly string[] DogMenu = {
            "Askal (aspin)", "Shih Tzu Chocoliver", "Shih Tzu Two-tone", "Shih Tzu Gold", "Shih Tzu Black", "Pomeranian", "Pug", "Poodle",
            "Chihuahua", "Husky", "Shiba Inu", "Golden Retriever", "Beagle", "Dalmatian", "Black Lab"
        };
    }

    // Where things are on the cat in one pose, so that markings and ears can follow it.
    class Rig
    {
        public PointF[] Ears;                 // The two ear tips. Null when this shape has no head.
        public PointF Face, Muzzle, Chest;    // Chest is left empty when there is none.
        public PointF[] Paws, Tail;           // The tail runs from its base to its tip.
        public RectangleF Trunk;              // Back and belly. Empty when there is none.
        public bool Profile, Pant, Bark;      // For dogs: head seen side on, tongue out, mouth open.
        public bool Back;                     // Seen from behind, so there is no face.
    }

    // Draws a solid-shape cat on an 80x64 logical canvas, facing right, feet on y = 60.
    static class CatArt
    {
        public const int W = 88, H = 70, Pad = 4;
        const int Content = 80;

        public static bool Sticker = true; // White border and soft shadow.
        static int pass;                   // 0 grey rim, 1 white or dark border, 2 the cat itself.
        static bool mirrored;              // Facing left, so it is the pet's left side that is nearest.
        static Size canvas;                // Pixel size of the picture being drawn.
        static Color outline;              // Border colour when the white border is off.
        static readonly Color Line = Color.FromArgb(255, 45, 30, 30);
        static readonly Color Pink = Color.FromArgb(255, 240, 130, 150);

        public static Bitmap Render(Pose pose, double t, Coat coat, float scale, bool faceLeft)
        {
            var bmp = new Bitmap((int)(W * scale), (int)(H * scale), PixelFormat.Format32bppPArgb);
            // Her left back foot is missing. Scratching and rolling are drawn one way round, so it is always right.
            if ((pose == Pose.Scratch || pose == Pose.Roll) && coat.NoLeftBackFoot) faceLeft = false;
            canvas = bmp.Size;
            mirrored = faceLeft;
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(scale, scale);
                g.TranslateTransform(Pad, 0);
                if (Sticker)
                    using (var oval = new GraphicsPath())
                    {
                        oval.AddEllipse(13, 57.5f, 48, 9);
                        using (var shadow = new PathGradientBrush(oval))
                        {
                            shadow.CenterColor = Color.FromArgb(70, 60, 40, 0);
                            shadow.SurroundColors = new[] { Color.FromArgb(0, 60, 40, 0) };
                            g.FillPath(shadow, oval);
                        }
                    }
                // The border is drawn for the whole cat first, so it never cuts across the body.
                outline = Edge(coat);
                for (pass = 0; pass <= 2; pass++)
                {
                var state = g.Save();
                if (faceLeft) { g.TranslateTransform(Content, 0); g.ScaleTransform(-1, 1); }
                if (pose == Pose.Walk) Walking(g, t, coat);
                else if (pose == Pose.Run) Running(g, t, coat);
                else if (pose == Pose.Sleep) Sleeping(g, t, coat);
                else if (pose == Pose.Roll) Rolling(g, t, coat);
                else if (pose == Pose.Stand) Standing(g, t, coat);
                else if (pose == Pose.Pounce) Pouncing(g, t, coat);
                else if (pose == Pose.Dizzy) Dizzy(g, t, coat);
                else if (pose == Pose.Lie) Lying(g, t, coat);
                else if (pose == Pose.Stretch) Stretching(g, t, coat);
                else
                {
                    if (pose == Pose.Scratch) // Head over towards the foot.
                    {
                        g.TranslateTransform(40, 60);
                        g.RotateTransform(-5);
                        g.TranslateTransform(-40, -60);
                    }
                    Sitting(g, pose, t, coat);
                }
                g.Restore(state);
                }
                pass = 2;
                // Text is drawn unmirrored.
                if (pose == Pose.Sleep && t > 0.4) Zzz(g, t - 0.4, faceLeft);
                if (pose == Pose.Meow) Bubble(g, faceLeft, !coat.Dog ? "meow!" : coat.Sound == "husky" ? "awoo!" : "woof!");
            }
            return bmp;
        }

        // Seen from her right side, the left back leg shows behind the belly, short of the ground.
        static void FarStump(Graphics g, Coat c, PointF hip, PointF end)
        {
            if (!c.NoLeftBackFoot || mirrored) return;
            using (var far = new Silhouette(c, new Rig()))
            {
                far.Stroke(10, hip, end);
                far.Draw(g, Blend(c.Fur, c.Dark, 0.35f), Edge(c));
            }
        }

        static void Blob(Graphics g, Color fill, float x, float y, float w, float h)
        {
            using (var b = new SolidBrush(fill)) g.FillEllipse(b, x, y, w, h);
            using (var p = new Pen(Line, 1.4f)) g.DrawEllipse(p, x, y, w, h);
        }

        static PointF P(double x, double y) { return new PointF((float)x, (float)y); }

        // The cat is one solid shape: every part is outlined first and filled afterwards,
        // so only the outer edge of the whole silhouette stays visible.
        class Silhouette : IDisposable
        {
            readonly List<GraphicsPath> parts = new List<GraphicsPath>();
            readonly List<float> widths = new List<float>(); // 0 = filled shape, otherwise a thick stroke.

            readonly Coat coat;
            readonly Rig rig;

            public Silhouette(Coat coat, Rig rig)
            {
                this.coat = coat;
                this.rig = rig;
                // Long-haired cats get a plume of a tail.
                if (coat.Fluff > 2 && rig.Tail != null)
                {
                    var plume = new PointF[rig.Tail.Length - 1];
                    Array.Copy(rig.Tail, 1, plume, 0, plume.Length);
                    var last = plume[plume.Length - 1];
                    var before = rig.Tail[rig.Tail.Length - 2];
                    plume[plume.Length - 1] = Between(last, before, (float)Math.Min(1, 4 / Distance(last, before)));
                    Stroke(8.5f, plume);
                }
                if (coat.Dog && rig.Ears != null)
                {
                    if (coat.Ears == Ears.Floppy) Skull(rig);
                    foreach (var flap in Flaps(coat, rig)) Flap(flap);
                    if (coat.Tuft == Tuft.Shaggy) Parting(rig);
                    if (rig.Profile) { var at = SnoutAt(coat, rig); Oval(at.X - 7, at.Y - 5.2f, 14, 10.4f); }
                    if (coat.Tuft == Tuft.Bow) Round(Crown(rig), 4.5f);
                    if (coat.Tuft == Tuft.Mane)
                    {
                        // Puffs round the cheeks seen from the front, round the back of the head seen side on.
                        float[] puffs = rig.Profile ? new[] { -15f, -2, -16, 6, -12, 13, -5, 17 } : new[] { -14f, 1, -15, 8, -11, 14, 11, 14, 15, 8, 14, 1 };
                        for (int i = 0; i < puffs.Length; i += 2) Round(P(rig.Face.X + puffs[i], rig.Face.Y + puffs[i + 1]), 4.6f);
                    }
                    if (coat.Tuft == Tuft.Curls)
                    {
                        foreach (var at in Topknot(rig)) Round(at, 5.5f);
                        foreach (var flap in Flaps(coat, rig)) foreach (var at in flap) Round(at, 3.2f);
                    }
                }
                // A poodle's clipped legs and tail end in pompoms; a pomeranian's tail is one big plume.
                if (coat.Tuft == Tuft.Shaggy) Fringe(rig);
                if ((coat.Tuft == Tuft.Curls || coat.Tuft == Tuft.Mane) && !rig.Trunk.IsEmpty)
                {
                    if (rig.Paws != null && coat.Tuft == Tuft.Curls) foreach (var paw in rig.Paws) Round(paw, 4.8f);
                    // Set a little back from the tip, so it stays on the canvas when the tail lies along the ground.
                    if (rig.Tail != null) Round(Between(rig.Tail[rig.Tail.Length - 1], rig.Tail[rig.Tail.Length - 2], coat.Tuft == Tuft.Mane ? 1 : 0.6f), coat.Tuft == Tuft.Mane ? 4 : 5.5f);
                }
            }

            void Add(GraphicsPath path, float width) { parts.Add(path); widths.Add(width); }

            // Moves the outline around each ear tip: folded and small ears come down, big ones grow out.
            PointF[] Shaped(PointF[] pts)
            {
                if (coat.Ears == Ears.Normal || rig.Ears == null) return pts;
                var result = (PointF[])pts.Clone();
                for (int i = 0; i < result.Length; i++)
                    foreach (var tip in rig.Ears)
                    {
                        // A floppy-eared dog has no points on top: whatever is near the cat's ears comes down, under the skull.
                        if (coat.Ears == Ears.Floppy)
                        {
                            if (Distance(pts[i], tip) < 12) result[i].Y = Math.Max(result[i].Y, tip.Y + 11);
                            continue;
                        }
                        double d = Distance(pts[i], tip), weight = d < 3.5 ? 1 : (8 - d) / 4.5;
                        if (weight <= 0) continue;
                        var move = EarShift(coat, rig, tip);
                        result[i].X += move.X * (float)weight;
                        result[i].Y += move.Y * (float)weight;
                    }
                return result;
            }

            public void Oval(float x, float y, float w, float h)
            {
                var path = new GraphicsPath();
                path.AddEllipse(x, y, w, h);
                Add(path, 0);
            }

            // Rounds off the head where the cat's ears were. A running head is already round, its ears laid back.
            void Round(PointF at, float r) { Oval(at.X - r, at.Y - r, r * 2, r * 2); }

            void Skull(Rig r)
            {
                PointF mid = Between(r.Ears[0], r.Ears[1], 0.5f);
                if (Math.Abs(mid.X - r.Face.X) > 10) return;
                bool shaggy = coat.Tuft == Tuft.Shaggy;
                float half = (float)Distance(r.Ears[0], r.Ears[1]) / 2 + (shaggy ? 8 : 5);
                Oval(mid.X - half, mid.Y + (shaggy ? 0 : 3), half * 2, shaggy ? 31 : 26);
            }

            // The top of a long-haired head: parted in the middle, with one lock that will not lie down.
            void Parting(Rig r)
            {
                PointF mid = Between(r.Ears[0], r.Ears[1], 0.5f);
                bool skull = Math.Abs(mid.X - r.Face.X) <= 10; // A running head is just the round face.
                PointF top = skull ? P(mid.X, mid.Y + 1) : P(r.Face.X - 4, r.Face.Y - 16);
                Round(P(top.X - 5.5, top.Y + 3), 6);
                Round(P(top.X + 5.5, top.Y + 3), 6);
                Tress(P(top.X + 3, top.Y + 3), P(top.X + 7, top.Y - 4), P(top.X + 13, top.Y - 2), 6);
                if (r.Profile)
                {
                    Round(P(r.Ears[0].X - 6, r.Ears[0].Y + 27), 7); // No gap between the ear and the neck.
                    var at = SnoutAt(coat, r);
                    Round(P(at.X + 3.4, at.Y + 1.6), 6); // A rounded chin, under the whole muzzle.
                }
            }

            // Long hair hanging from the body, and a feathery plume of a tail.
            void Fringe(Rig r)
            {
                if (r.Tail != null)
                {
                    // Hair streams off along the tail and droops, so that it reads as one soft plume.
                    Stroke(10, r.Tail);
                    for (int i = 1; i < r.Tail.Length; i++)
                    {
                        PointF at = r.Tail[i], from = r.Tail[i - 1];
                        float length = (float)Math.Max(1, Distance(at, from)), x = (at.X - from.X) / length, y = (at.Y - from.Y) / length;
                        for (int way = -1; way <= 1; way += 2)
                            Tress(from, P(at.X - way * y * 5, at.Y + way * x * 5), P(at.X + x * 4 - way * y * 5.5, at.Y + y * 4 + way * x * 5.5 + 3.5), 10);
                        if (i == r.Tail.Length - 1) Tress(at, P(at.X + x * 5, at.Y + y * 5), P(at.X + x * 8, at.Y + y * 8 + 5), 10);
                    }
                }
                if (r.Trunk.IsEmpty) return;
                float[] drop = { 0.34f, 0.42f, 0.3f, 0.36f, 0.28f, 0.43f, 0.33f };
                int strand = 0;
                foreach (float u in new[] { 0f, 0.15f, 0.33f, 0.5f, 0.66f, 0.85f, 1f })
                {
                    float lean = (u - 0.5f) * 8, length = r.Trunk.Height * drop[strand++];
                    PointF root = In(r.Trunk, u, u == 0 || u == 1 ? 0.45f : 0.68f);
                    Tress(root, P(root.X + lean * 0.9, root.Y + length * 0.55), P(root.X + lean * 0.6, root.Y + length), 9);
                }
            }

            void Tress(PointF root, PointF bend, PointF tip, float width)
            {
                var path = new GraphicsPath();
                path.AddClosedCurve(LockPoints(root, bend, tip, width), 0.35f);
                Add(path, 0);
            }

            // A rounded shape that stays put, whatever the ears are like.
            void Flap(PointF[] pts)
            {
                var path = new GraphicsPath();
                path.AddClosedCurve(pts, Tension(coat));
                Add(path, 0);
            }

            public void Stroke(float width, params PointF[] pts)
            {
                // GDI+ can answer "Out of memory" to a line with next to no length. An empty one draws nothing,
                // and a very short one is the dot it would have looked like.
                double reach = 0;
                foreach (var at in pts) reach = Math.Max(reach, Distance(at, pts[0]));
                if (reach < 0.5) { if (reach > 0) Round(pts[0], width / 2); return; }
                var path = new GraphicsPath();
                path.AddCurve(pts);
                Add(path, width);
            }

            // Closed shape made of bezier segments (3n + 1 points).
            public void Shape(params PointF[] pts)
            {
                var path = new GraphicsPath();
                path.AddBeziers(Shaped(pts));
                path.CloseFigure();
                Add(path, 0);
            }

            public void Contour(params PointF[][] runs)
            {
                var path = new GraphicsPath(FillMode.Winding);
                foreach (var run in runs) path.AddCurve(Shaped(run), 0.45f);
                path.CloseFigure();
                Add(path, 0);
            }

            // A short thick leg ending in a round paw, its toe nudged forward (+x).
            public void Leg(float hipX, float hipY, float footX, float footY)
            {
                Contour(new[] { P(hipX - 6.2, hipY), P(hipX + 6.2, hipY), P(footX + 6.4, footY - 5), P(footX + 7.8, footY - 0.6), P(footX + 5.6, footY + 3.2),
                                P(footX, footY + 4), P(footX - 5.2, footY + 2.8), P(footX - 6.4, footY - 2), P(hipX - 6.2, hipY) });
            }

            // The same round paw on a limb that reaches in any direction, from (ax, ay) to the tip (bx, by).
            public void Limb(float ax, float ay, float bx, float by)
            {
                double dx = bx - ax, dy = by - ay, length = Math.Sqrt(dx * dx + dy * dy), ux = dx / length, uy = dy / length;
                // Points are (distance along the limb, distance to the side).
                double[] shape = { 0, -5.7, length * 0.5, -5.6, length - 6, -6.2, length - 1.4, -4.5, length, 0,
                                   length - 1.4, 4.5, length - 6, 6.2, length * 0.5, 5.6, 0, 5.7 };
                var run = new PointF[shape.Length / 2];
                for (int i = 0; i < run.Length; i++)
                    run[i] = P(ax + ux * shape[2 * i] - uy * shape[2 * i + 1], ay + uy * shape[2 * i] + ux * shape[2 * i + 1]);
                Contour(run);
            }

            public void Outline(Graphics g, Color color, float extra)
            {
                for (int i = 0; i < parts.Count; i++)
                    using (var p = new Pen(color, widths[i] + extra))
                    {
                        p.StartCap = p.EndCap = LineCap.Round;
                        p.LineJoin = LineJoin.Round;
                        g.DrawPath(p, parts[i]);
                    }
            }

            void Fill(Graphics g, Brush brush)
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    if (widths[i] == 0) g.FillPath(brush, parts[i]);
                    float width = widths[i] + coat.Fluff;
                    if (width > 0)
                        using (var p = new Pen(brush, width))
                        {
                            p.StartCap = p.EndCap = LineCap.Round;
                            p.LineJoin = LineJoin.Round;
                            g.DrawPath(p, parts[i]);
                        }
                }
            }

            // Markings are painted on their own sheet and then used as the paint for the shape,
            // so they stop smoothly at its edge.
            void Mark(Graphics g)
            {
                using (var sheet = new Bitmap(canvas.Width, canvas.Height, PixelFormat.Format32bppPArgb))
                {
                    using (var paint = Graphics.FromImage(sheet))
                    using (var world = g.Transform)
                    {
                        paint.SmoothingMode = SmoothingMode.AntiAlias;
                        paint.Transform = world;
                        Markings(paint, coat, rig);
                    }
                    using (var brush = new TextureBrush(sheet))
                    using (var back = g.Transform)
                    {
                        back.Invert();
                        brush.Transform = back;
                        Fill(g, brush);
                    }
                }
            }

            public void Draw(Graphics g, Color fill, Color edge)
            {
                if (pass == 0) { if (Sticker) Outline(g, Color.FromArgb(255, 216, 216, 212), 4.9f + coat.Fluff); }
                else if (pass == 1) Outline(g, Sticker ? Color.FromArgb(255, 250, 250, 246) : outline, (Sticker ? 4.2f : 2.2f) + coat.Fluff);
                else
                {
                    using (var brush = new SolidBrush(fill)) Fill(g, brush);
                    if (coat.Pattern != Pattern.Solid || coat.Ears == Ears.Folded || coat.Fluff > 0) Mark(g);
                    if (coat.Dog && rig.Ears != null) DogFace(g, coat, rig);
                }
            }

            public void Dispose() { foreach (var part in parts) part.Dispose(); }
        }

        static Color Edge(Coat c)
        {
            return Color.FromArgb(255, c.Dark.R * 3 / 4, c.Dark.G * 3 / 4, c.Dark.B * 3 / 4);
        }

        static double Distance(PointF a, PointF b) { return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }

        static PointF Between(PointF a, PointF b, float k) { return new PointF(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k); }

        static PointF EarShift(Coat c, Rig rig, PointF tip)
        {
            if (c.Ears == Ears.Folded) return new PointF(0, 4.5f);
            if (c.Ears == Ears.Small) return new PointF(0, 2.4f);
            if (c.Ears != Ears.Big) return PointF.Empty;
            float away = (float)(4.5 / Distance(tip, rig.Face));
            return new PointF((tip.X - rig.Face.X) * away, (tip.Y - rig.Face.Y) * away);
        }

        // The middle of a paw on a limb that ends at (bx, by).
        static PointF PawAt(float ax, float ay, float bx, float by) { return Between(P(bx, by), P(ax, ay), (float)(4 / Distance(P(ax, ay), P(bx, by)))); }

        static Rig HeadRig(float x, float y)
        {
            return new Rig { Ears = new[] { P(x - 8.8, y - 18), P(x + 8.8, y - 19) }, Face = P(x, y + 1), Muzzle = P(x, y + 9) };
        }

        static void Spot(Graphics g, Color color, PointF at, float rx, float ry)
        {
            using (var b = new SolidBrush(color)) g.FillEllipse(b, at.X - rx, at.Y - ry, rx * 2, ry * 2);
        }

        static void Streak(Graphics g, Color color, float width, params PointF[] pts)
        {
            using (var p = new Pen(color, width))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawCurve(p, pts);
            }
        }

        // The outline of a lock of hair: broad where it grows, bending on the way, ending in a point.
        static PointF[] LockPoints(PointF root, PointF bend, PointF tip, float width)
        {
            float k = width / 2 / (float)Math.Max(1, Distance(root, tip));
            float x = (root.Y - tip.Y) * k, y = (tip.X - root.X) * k;
            return new[] { OnFloor(root.X + x, root.Y + y), OnFloor(bend.X + x * 0.8, bend.Y + y * 0.8), OnFloor(tip.X, tip.Y),
                           OnFloor(bend.X - x * 0.8, bend.Y - y * 0.8), OnFloor(root.X - x, root.Y - y) };
        }

        // Long hair rests on the floor when he lies down.
        static PointF OnFloor(double x, double y) { return P(x, Math.Min(y, 63)); }

        static void Lock(Graphics g, Color color, PointF root, PointF bend, PointF tip, float width)
        {
            using (var b = new SolidBrush(color)) g.FillClosedCurve(b, LockPoints(root, bend, tip, width), FillMode.Winding, 0.35f);
        }

        static PointF In(RectangleF r, float u, float v) { return new PointF(r.X + r.Width * u, r.Y + r.Height * v); }

        // An uneven blob, for patches of colour.
        static void Patch(Graphics g, Color color, PointF at, float rx, float ry)
        {
            float[] uneven = { 1.05f, 1.15f, 1.05f, 0.85f, 0.9f, 1.1f, 0.95f, 0.85f };
            var pts = new PointF[uneven.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                double a = i * 2 * Math.PI / pts.Length;
                pts[i] = P(at.X + Math.Cos(a) * rx * uneven[i], at.Y + Math.Sin(a) * ry * uneven[i]);
            }
            using (var b = new SolidBrush(color)) g.FillClosedCurve(b, pts, FillMode.Winding, 0.5f);
        }

        // Colour that fades out towards its edge.
        static void Smudge(Graphics g, Color color, PointF at, float rx, float ry)
        {
            using (var oval = new GraphicsPath())
            {
                oval.AddEllipse(at.X - rx, at.Y - ry, rx * 2, ry * 2);
                using (var b = new PathGradientBrush(oval))
                {
                    b.CenterColor = color;
                    b.SurroundColors = new[] { Color.FromArgb(0, color) };
                    b.FocusScales = new PointF(0.55f, 0.55f);
                    g.FillPath(b, oval);
                }
            }
        }

        // A pale muzzle that runs smoothly down into the chest.
        // From behind: the stripe down a tabby's spine and over its crown, and the colour of the ears.
        static void BackMarks(Graphics g, Coat c, Rig r)
        {
            bool tabby = FromPhotos(c) || c.Pattern == Pattern.Stripes;
            if (tabby && !r.Trunk.IsEmpty)
                Streak(g, Color.FromArgb(150, c.Dark), 3.5f, In(r.Trunk, 0.5f, 0.06f), In(r.Trunk, 0.53f, 0.4f), In(r.Trunk, 0.5f, 0.74f));
            if (r.Ears == null) return;
            if (FromPhotos(c) || c.Pattern == Pattern.Points)
                foreach (var ear in r.Ears) Smudge(g, c.Dark, P(ear.X + EarShift(c, r, ear).X, ear.Y + EarShift(c, r, ear).Y), 6.5f, 6.5f);
            if (c.Pattern == Pattern.Calico)
            {
                Patch(g, Color.FromArgb(255, 52, 42, 40), Between(r.Ears[0], r.Face, 0.18f), 9, 9);
                Patch(g, Color.FromArgb(255, 240, 148, 50), Between(r.Ears[1], r.Face, 0.18f), 9, 9);
            }
            PointF mid = Between(r.Ears[0], r.Ears[1], 0.5f);
            for (int i = -1; tabby && i <= 1; i++)
                Streak(g, c.Dark, 1.8f, P(mid.X + i * 3.6, mid.Y + 9), P(mid.X + i * 2.8, mid.Y + 18));
        }

        static void Bib(Graphics g, Color color, Rig r, float size)
        {
            if (r.Ears == null || r.Back) return;
            PointF m = r.Muzzle, c = r.Chest;
            if (c.IsEmpty) { Spot(g, color, m, size, size * 0.7f); return; }
            using (var b = new SolidBrush(color))
                g.FillClosedCurve(b, new[] { P(m.X, m.Y - size * 0.6), P(m.X + size, m.Y - 1), P(c.X + size, c.Y), P(c.X + 2, c.Y + size),
                                             P(c.X - size * 0.8, c.Y + 2), P(m.X - size, m.Y + 1) }, FillMode.Winding, 0.5f);
        }

        // A brown tabby with a ginger belly and nose bridge, a cream muzzle, one dark paw and one cream one.
        static void TorbieMarks(Graphics g, Coat c, Rig r, Func<float, float, PointF> onBrow)
        {
            Color ginger = Color.FromArgb(230, 201, 140, 84), cream = Color.FromArgb(150, c.Belly);
            if (!r.Trunk.IsEmpty)
            {
                Smudge(g, ginger, In(r.Trunk, 0.55f, 0.95f), r.Trunk.Width * 0.6f, r.Trunk.Height * 0.8f);
                for (int i = 0; i < 5; i++)
                {
                    if (!r.Profile && i > 0 && i < 4) continue; // Seen from the front, only the sides show.
                    float u = 0.06f + 0.19f * i;
                    Streak(g, c.Dark, 2.6f, In(r.Trunk, u, -0.2f), In(r.Trunk, u + 0.07f, 0.2f), In(r.Trunk, u + 0.04f, 0.48f));
                }
                foreach (var at in r.Back ? new PointF[0] : new[] { P(0.3, 0.72), P(0.5, 0.82), P(0.68, 0.68) })
                    Spot(g, Color.FromArgb(160, c.Dark), In(r.Trunk, at.X, at.Y), 2, 1.5f);
            }
            if (!r.Chest.IsEmpty) Smudge(g, ginger, r.Chest, 13, 13);
            if (!r.Chest.IsEmpty && !r.Profile)
                Streak(g, c.Dark, 2, P(r.Chest.X - 10, r.Chest.Y - 4), P(r.Chest.X - 3, r.Chest.Y - 1.5), P(r.Chest.X + 3, r.Chest.Y - 1.5), P(r.Chest.X + 10, r.Chest.Y - 4));
            if (r.Tail != null) Rings(g, c.Dark, r.Tail);
            if (r.Paws != null)
                for (int i = 0; i < r.Paws.Length; i++) if (!r.Paws[i].IsEmpty) Spot(g, i % 2 == 0 ? Color.FromArgb(215, c.Dark) : c.Belly, r.Paws[i], 6, 4.6f);
            if (r.Ears == null || r.Back) return;

            PaleEars(g, c, r, Color.FromArgb(255, 235, 205, 190));
            // The M on the forehead, stripes on the cheeks, cream round the eyes.
            Streak(g, c.Dark, 1.5f, onBrow(-7, 6), onBrow(-4.5f, 1.2f), onBrow(0, 5), onBrow(4.5f, 1.2f), onBrow(7, 6));
            for (int side = -1; !r.Profile && side <= 1; side += 2)
            {
                Smudge(g, cream, onBrow(side * 6.2f, 10.5f), 6.5f, 6);
                Streak(g, c.Dark, 1.6f, onBrow(side * 10.5f, 12.5f), onBrow(side * 13, 14), onBrow(side * 16.5f, 14));
                Streak(g, c.Dark, 1.6f, onBrow(side * 10, 16), onBrow(side * 12.5f, 18.5f), onBrow(side * 15.5f, 19));
            }

            LittleFace(g, c, r, ginger);
        }

        static bool FromPhotos(Coat c) { return c.Pattern == Pattern.Torbie || c.Pattern == Pattern.Smoky; }

        static void PaleEars(Graphics g, Coat c, Rig r, Color inner)
        {
            foreach (var ear in r.Ears)
            {
                PointF shift = EarShift(c, r, ear);
                PointF tip = P(ear.X + shift.X, ear.Y + shift.Y + 2.5), low = Between(ear, r.Face, 0.36f);
                using (var b = new SolidBrush(inner))
                    g.FillClosedCurve(b, new[] { tip, P(low.X + 3.4, low.Y), P(low.X - 3.4, low.Y) }, FillMode.Winding, 0.25f);
            }
        }

        // A neat little face: cream muzzle and chin, a coloured nose bridge, small mouth.
        static void LittleFace(Graphics g, Coat c, Rig r, Color bridge)
        {
            PointF muzzle = Between(r.Face, r.Muzzle, 0.85f), nose = Between(r.Face, r.Muzzle, 0.6f);
            Smudge(g, bridge, Between(r.Face, r.Muzzle, 0.3f), 4.5f, 6);
            Spot(g, c.Belly, P(muzzle.X, muzzle.Y + 3), 4.2f, 3.2f);
            for (int side = -1; side <= 1; side += 2) Spot(g, c.Belly, P(muzzle.X + side * 3.2, muzzle.Y), 5, 4.2f);
            var ink = Color.FromArgb(255, 62, 40, 30);
            Streak(g, ink, 0.8f, P(nose.X, nose.Y + 1), P(nose.X, nose.Y + 2.8));
            Streak(g, ink, 0.8f, P(nose.X - 2.8, nose.Y + 3), P(nose.X - 1.4, nose.Y + 4), P(nose.X, nose.Y + 2.8), P(nose.X + 1.4, nose.Y + 4), P(nose.X + 2.8, nose.Y + 3));
            var tipOfNose = new[] { P(nose.X - 2.6, nose.Y - 1.2), P(nose.X + 2.6, nose.Y - 1.2), P(nose.X, nose.Y + 1.6) };
            using (var p = new Pen(Color.FromArgb(150, ink), 0.8f)) g.DrawClosedCurve(p, tipOfNose, 0.35f, FillMode.Winding);
            using (var b = new SolidBrush(c.Nose)) g.FillClosedCurve(b, tipOfNose, FillMode.Winding, 0.35f);
        }

        // A grey tabby: shaded along the back, thin clean stripes, pale chest and muzzle, black tail tip.
        static void SmokyMarks(Graphics g, Coat c, Rig r, Func<float, float, PointF> onBrow)
        {
            Color black = c.Dark, pale = c.Belly, tan = Blend(c.Fur, c.Belly, 0.5f);
            if (!r.Trunk.IsEmpty)
            {
                if (r.Profile) Smudge(g, Color.FromArgb(150, black), In(r.Trunk, 0.3f, -0.02f), r.Trunk.Width * 0.5f, r.Trunk.Height * 0.45f);
                Smudge(g, Color.FromArgb(200, pale), In(r.Trunk, 0.6f, 1.05f), r.Trunk.Width * 0.45f, r.Trunk.Height * 0.5f);
                for (int i = 0; r.Profile && i < 4; i++)
                {
                    float u = 0.1f + 0.21f * i;
                    Streak(g, black, 2.6f, In(r.Trunk, u, 0), In(r.Trunk, u + 0.08f, 0.28f), In(r.Trunk, u + 0.02f, 0.56f));
                }
                for (int side = -1; !r.Profile && side <= 1; side += 2)
                    for (int i = 0; i < 2; i++)
                        Streak(g, black, 2.2f, In(r.Trunk, 0.5f + side * 0.54f, 0.3f + 0.22f * i), In(r.Trunk, 0.5f + side * 0.39f, 0.37f + 0.22f * i), In(r.Trunk, 0.5f + side * 0.34f, 0.47f + 0.22f * i));
            }
            if (!r.Chest.IsEmpty)
            {
                Smudge(g, Color.FromArgb(235, pale), P(r.Chest.X, r.Chest.Y - 1), 12, 12);
                if (!r.Profile) Streak(g, black, 1.8f, P(r.Chest.X - 10, r.Chest.Y - 4), P(r.Chest.X - 3, r.Chest.Y - 1.5), P(r.Chest.X + 3, r.Chest.Y - 1.5), P(r.Chest.X + 10, r.Chest.Y - 4));
            }
            if (r.Tail != null) { Rings(g, black, r.Tail); Smudge(g, black, r.Tail[r.Tail.Length - 1], 8, 8); }
            if (r.Paws != null)
                foreach (var paw in r.Paws)
                {
                    Spot(g, tan, paw, 6, 4.6f);
                    for (int i = -1; i <= 1; i += 2) Streak(g, Color.FromArgb(170, black), 0.7f, P(paw.X + i * 2, paw.Y + 1.2), P(paw.X + i * 2, paw.Y + 4));
                }
            if (r.Ears == null || r.Back) return;
            foreach (var ear in r.Ears)
            {
                PointF shift = EarShift(c, r, ear);
                Smudge(g, black, P(ear.X + shift.X, ear.Y + shift.Y), 6, 6);
            }
            PaleEars(g, c, r, Color.FromArgb(255, 205, 160, 146));
            for (int i = -1; i <= 1; i++) Streak(g, black, 1.3f, onBrow(i * 2.8f, -4.5f), onBrow(i * 2.1f, -1), onBrow(i * 1.6f, 3));
            for (int side = -1; side <= 1; side += 2)
            {
                Streak(g, black, 2, onBrow(side * 6.6f, 0), onBrow(side * 5.8f, 3.6f));
                if (r.Profile) continue;
                Smudge(g, Color.FromArgb(215, pale), onBrow(side * 6.4f, 11), 7.5f, 6.5f);
                Streak(g, black, 1.4f, onBrow(side * 10.8f, 11.5f), onBrow(side * 13.8f, 13), onBrow(side * 17, 12.5f));
            }
            LittleFace(g, c, r, Color.FromArgb(220, tan));
            PointF muzzle = Between(r.Face, r.Muzzle, 0.85f);
            for (int side = -1; side <= 1; side += 2)
                foreach (var dot in new[] { P(4.6, -0.6), P(6.6, 0.4), P(5, 1.6) })
                    Spot(g, black, P(muzzle.X + side * dot.X, muzzle.Y + dot.Y), 0.6f, 0.6f);
        }

        // Bars across the tail.
        static void Rings(Graphics g, Color color, PointF[] tail)
        {
            for (int i = 1; i < tail.Length; i++)
            {
                PointF at = Between(tail[i - 1], tail[i], 0.6f);
                float length = (float)Distance(tail[i - 1], tail[i]);
                float ux = (tail[i].X - tail[i - 1].X) / length, uy = (tail[i].Y - tail[i - 1].Y) / length;
                Streak(g, color, 3, P(at.X - uy * 8, at.Y + ux * 8), P(at.X + uy * 8, at.Y - ux * 8));
            }
        }

        // Dogs share the cat's body in every pose; the ears, snout, nose and tongue set them apart.
        static PointF SnoutAt(Coat c, Rig r) { return r.Profile ? P(r.Muzzle.X + 5 * c.Snout, r.Muzzle.Y - 0.5) : P(r.Muzzle.X, r.Muzzle.Y + 0.5); }

        // The top of the head. A running dog's ears are laid back, so there it is found from the face.
        static PointF Crown(Rig r)
        {
            PointF mid = Between(r.Ears[0], r.Ears[1], 0.5f);
            return Math.Abs(mid.X - r.Face.X) > 10 ? P(r.Face.X - 3, r.Face.Y - 10) : P(mid.X, mid.Y + 6);
        }

        static PointF[] Topknot(Rig r)
        {
            PointF top = Crown(r);
            return new[] { P(top.X - 5, top.Y - 1), P(top.X, top.Y - 4), P(top.X + 5, top.Y - 1) };
        }

        // The outlines of the floppy ears, wider at the bottom. Side on, only the near one shows.
        static IEnumerable<PointF[]> Flaps(Coat c, Rig r)
        {
            if (c.Ears != Ears.Floppy) yield break;
            // Each point is (outwards from the face, down from where the ear tip would be).
            float[] shape = c.Tuft == Tuft.Shaggy
                ? r.Profile ? new[] { -2f, 9, -8, 10, -11.5f, 17, -12.5f, 24, -12.5f, 30, -9, 27, -7.5f, 33, -4.5f, 28, -1, 30, 0, 24, 1.5f, 18, 1, 13 }
                            : new[] { -3f, 9, 4, 6.5f, 10, 10, 13.5f, 18, 15, 27, 16.5f, 36, 12.5f, 33, 11.5f, 41, 8, 35, 4.5f, 39, 3, 30, 1, 23, 0, 14 }
                : r.Profile
                ? new[] { -3f, 9, -8, 10, -8.5f, 18, -7, 25, -2, 27, 1, 21, 0, 13 }
                : new[] { -3f, 9, 2.5f, 9, 6.5f, 16, 7, 24, 3, 27, -1, 22, -1, 15 };
            for (int i = 0; i < (r.Profile ? 1 : 2); i++)
            {
                PointF tip = r.Ears[i];
                float side = tip.X < r.Face.X ? -1 : 1;
                var outline = new PointF[shape.Length / 2];
                for (int j = 0; j < outline.Length; j++)
                {
                    outline[j] = P(tip.X + side * shape[2 * j], tip.Y + 9 + (shape[2 * j + 1] - 9) * c.EarDrop);
                    if (c.Tuft == Tuft.Shaggy) outline[j] = OnFloor(outline[j].X, outline[j].Y);
                }
                yield return outline;
            }
        }

        static void DogFace(Graphics g, Coat c, Rig r)
        {
            Color rim = c.Fur.GetBrightness() < 0.35f ? Color.FromArgb(120, 150, 150, 160) : Edge(c);
            foreach (var flap in Flaps(c, r))
            {
                bool hairy = c.Tuft == Tuft.Shaggy;
                using (var p = new Pen(hairy ? Color.FromArgb(150, Edge(c)) : rim, hairy ? 1 : c.Fluff + 1.4f)) g.DrawClosedCurve(p, flap, Tension(c), FillMode.Winding);
                using (var b = new SolidBrush(hairy ? Blend(c.Fur, c.Dark, 0.5f) : c.Dark)) g.FillClosedCurve(b, flap, FillMode.Winding, Tension(c));
                if (c.Tuft == Tuft.Curls) foreach (var at in flap) Spot(g, c.Dark, at, 3.2f, 3.2f);
            }
            if (c.Tuft == Tuft.Shaggy) EarHair(g, c, r);
            if (c.Tuft == Tuft.Curls) foreach (var at in Topknot(r)) { Spot(g, c.Fur, at, 5.2f, 5.2f); Curl(g, c.Dark, at); }
            if (r.Back) return;

            PointF snout = SnoutAt(c, r);
            float rx = r.Profile ? 6.6f : 8, ry = r.Profile ? 5 : 6;
            bool mask = c.Pattern == Pattern.Mask, shaggy = c.Tuft == Tuft.Shaggy;
            if (!shaggy) Spot(g, mask ? c.Dark : c.Belly, snout, rx, ry);
            if (!r.Profile && !shaggy)
                using (var p = new Pen(Color.FromArgb(80, rim), 0.8f)) g.DrawEllipse(p, snout.X - rx, snout.Y - ry, rx * 2, ry * 2);

            var ink = mask ? c.Belly : Color.FromArgb(255, 30, 20, 18);
            PointF nose = r.Profile ? P(snout.X + 5, snout.Y - 2.2) : P(snout.X, snout.Y - 2.6);
            PointF lip = r.Profile ? P(snout.X + 2, snout.Y + 2.4) : P(snout.X, snout.Y + 1.8);
            if (shaggy)
            {
                nose = P(snout.X + (r.Profile ? 3.5 : 0), snout.Y - 3.1);
                HairyFace(g, c, r, snout, nose);
            }
            if (c.Tuft == Tuft.Bow) // A shih tzu's long moustache, falling away from the nose.
                for (int side = -1; side <= (r.Profile ? -1 : 1); side += 2)
                {
                    PointF[] tuft = { P(nose.X, nose.Y + 1), P(nose.X + side * 6, nose.Y + 1.5), P(nose.X + side * 12, nose.Y + 6.5),
                                      P(nose.X + side * 7.5, nose.Y + 6), P(nose.X + side * 6, nose.Y + 8), P(nose.X + side * 1.5, nose.Y + 4.5) };
                    using (var p = new Pen(Color.FromArgb(60, rim), 0.8f)) g.DrawClosedCurve(p, tuft, 0.5f, FillMode.Winding);
                    using (var b = new SolidBrush(c.Belly)) g.FillClosedCurve(b, tuft, FillMode.Winding, 0.5f);
                }
            if (r.Bark)
            {
                Spot(g, Line, P(lip.X, lip.Y + 1.6), 3.2f, 3.4f);
                Spot(g, Pink, P(lip.X, lip.Y + 3), 2.2f, 1.5f);
            }
            else
            {
                if (r.Pant)
                {
                    Spot(g, Line, P(lip.X, lip.Y + 2.8), 2.9f, 3.6f);
                    Spot(g, Pink, P(lip.X, lip.Y + 2.7), 2.2f, 2.9f);
                }
                if (r.Profile) Streak(g, ink, 0.9f, P(nose.X - 0.5, nose.Y + 2), lip, P(snout.X - 3.5, snout.Y + 1.8));
                else
                {
                    Streak(g, ink, 0.9f, nose, lip);
                    Streak(g, ink, 0.9f, P(lip.X - 3, lip.Y - 0.3), P(lip.X - 1.5, lip.Y + 0.7), lip, P(lip.X + 1.5, lip.Y + 0.7), P(lip.X + 3, lip.Y - 0.3));
                }
            }
            Spot(g, c.Nose, nose, shaggy ? 3.8f : 2.9f, shaggy ? 2.9f : 2.3f);
            if (shaggy) // Nostrils.
                for (int side = r.Profile ? 1 : -1; side <= 1; side += 2)
                    Spot(g, Color.FromArgb(190, c.Dark), P(nose.X + side * 1.5, nose.Y + 0.6), 0.8f, 0.65f);
            Spot(g, Color.FromArgb(190, Color.White), P(nose.X - 0.9, nose.Y - 0.8), 0.8f, 0.55f);
            if (c.Tuft == Tuft.Bow) Bow(g, P(Crown(r).X, Crown(r).Y - 1));
        }

        // The hair that hangs down a long ear.
        static void EarHair(Graphics g, Coat c, Rig r)
        {
            Color light = Blend(c.Fur, c.Belly, 0.4f), gold = Color.FromArgb(150, c.Belly);
            for (int i = 0; i < (r.Profile ? 1 : 2); i++)
            {
                PointF tip = r.Ears[i];
                float side = tip.X < r.Face.X ? -1 : 1;
                Func<double, double, PointF> at = (out_, down) => P(tip.X + side * out_, tip.Y + (r.Profile ? 9 + (down - 9) * 0.8 : down));
                Lock(g, c.Fur, at(3, 8), at(13.5, 20), at(12.5, 35), 7);
                Lock(g, light, at(3, 9), at(11, 19), at(9, 31), 3.2f);
                Lock(g, c.Fur, at(0, 12), at(7.5, 23), at(4.5, 36), 4.5f);
                Lock(g, gold, at(6, 10), at(14, 18), at(13.5, 29), 1.8f);
                Lock(g, light, at(1, 16), at(5, 24), at(5, 33), 2);
            }
        }

        // A long coat's face: hair parted in the middle and swept to both sides, round a tidy muzzle.
        static void HairyFace(Graphics g, Coat c, Rig r, PointF snout, PointF nose)
        {
            Color light = Blend(c.Fur, c.Belly, 0.4f), gold = Color.FromArgb(160, c.Belly);
            PointF face = r.Face;
            for (int side = -1; side <= 1; side += 2)
            {
                if (r.Profile && side > 0) continue; // Side on, only the hair at the back of the face shows.
                Func<double, double, PointF> at = (across, down) => P(face.X + side * across, face.Y + down);
                Lock(g, c.Fur, at(-0.5, -19), at(11, -16), at(18, 5), 9);
                Lock(g, light, at(0.5, -19.5), at(10, -15), at(15.5, -1), 5.5f);
                Lock(g, c.Dark, at(2, -15), at(9, -11), at(13.5, -3), 2.6f);
                Lock(g, gold, at(2.5, -18.5), at(11.5, -14), at(17, -2), 1.8f);
                Lock(g, light, at(0.5, -18), at(4.5, -13), at(10.5, -9), 3.4f);
            }

            // A neat round muzzle: two soft pads with a gentle shadow under them.
            float x = nose.X, y = nose.Y;
            var blush = Color.FromArgb(105, 255, 122, 138);
            for (int pad = 0; pad < 2; pad++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float half = r.Profile && side > 0 ? 0.6f : 1;
                    Spot(g, pad == 0 ? Color.FromArgb(150, c.Dark) : Blend(c.Fur, c.Belly, 0.5f),
                         P(x + side * 3.4 * half, y + (pad == 0 ? 4.6 : 3.6)), (pad == 0 ? 6.6f : 5.8f) * half, pad == 0 ? 5.4f : 4.7f);
                }
            for (int side = -1; side <= (r.Profile ? -1 : 1); side += 2)
                Smudge(g, blush, P(snout.X + side * (r.Profile ? 9 : 11.5), y), 4.4f, 3);
        }

        // A little ribbon on the topknot.
        static void Bow(Graphics g, PointF at)
        {
            var red = Color.FromArgb(255, 226, 72, 100);
            using (var b = new SolidBrush(red))
            using (var p = new Pen(Line, 0.7f) { LineJoin = LineJoin.Round })
                for (int side = -1; side <= 1; side += 2)
                {
                    var loop = new[] { at, P(at.X + side * 7, at.Y - 4), P(at.X + side * 7, at.Y + 3.5) };
                    g.FillPolygon(b, loop);
                    g.DrawPolygon(p, loop);
                }
            Spot(g, red, at, 2.3f, 2.3f);
            using (var p = new Pen(Line, 0.7f)) g.DrawEllipse(p, at.X - 2.3f, at.Y - 2.3f, 4.6f, 4.6f);
        }

        // One ringlet of a curly coat.
        static void Curl(Graphics g, Color color, PointF at)
        {
            using (var p = new Pen(color, 0.9f)) g.DrawArc(p, at.X - 2.2f, at.Y - 2.2f, 4.4f, 4.4f, 20, 250);
        }

        // A dog's tail keeps wagging fast and wide.
        static float Wag(Coat c, double t, double speed, float reach)
        {
            return (float)Math.Sin(t * (c.Dog ? 16 : speed)) * reach * (c.Dog ? 1.5f : 1);
        }

        static void Markings(Graphics g, Coat c, Rig r)
        {
            bool head = r.Ears != null && !r.Back, body = !r.Trunk.IsEmpty, chest = !r.Chest.IsEmpty;
            PointF mid = head ? Between(r.Ears[0], r.Ears[1], 0.5f) : PointF.Empty;
            PointF brow = head ? Between(mid, r.Face, 0.45f) : PointF.Empty;
            // Sideways and downwards on the head, whichever way it is turned.
            float wide = head ? (float)Distance(r.Ears[0], r.Ears[1]) : 1;
            PointF side = head ? new PointF((r.Ears[1].X - r.Ears[0].X) / wide, (r.Ears[1].Y - r.Ears[0].Y) / wide) : PointF.Empty;
            Func<float, float, PointF> onBrow = (across, down) => P(brow.X + side.X * across - side.Y * down, brow.Y + side.Y * across + side.X * down);

            if (c.Pattern == Pattern.Points)
            {
                if (r.Tail != null) Streak(g, c.Dark, 14, r.Tail);
                if (head)
                {
                    Smudge(g, c.Dark, Between(r.Face, r.Muzzle, 0.45f), 13.5f, 12.5f);
                    foreach (var ear in r.Ears) Smudge(g, c.Dark, Between(ear, r.Face, 0.14f), 9.5f, 9.5f);
                }
                if (r.Paws != null) foreach (var paw in r.Paws) Smudge(g, c.Dark, paw, 9, 8);
            }
            else if (c.Pattern == Pattern.Bicolor || c.Pattern == Pattern.Saddle)
            {
                if (body && c.Pattern == Pattern.Saddle)
                    Patch(g, Color.FromArgb(255, 45, 36, 34), In(r.Trunk, 0.36f, 0.12f), r.Trunk.Width * 0.38f, r.Trunk.Height * 0.42f);
                if (body) Spot(g, c.Belly, In(r.Trunk, 0.6f, 1), r.Trunk.Width * 0.36f, r.Trunk.Height * 0.3f);
                Bib(g, c.Belly, r, 10);
                if (r.Paws != null) foreach (var paw in r.Paws) Spot(g, c.Belly, paw, 7.5f, 7);
                if (r.Tail != null) Spot(g, c.Belly, r.Tail[r.Tail.Length - 1], 7.5f, 7.5f);
            }
            else if (c.Pattern == Pattern.Calico)
            {
                Color orange = Color.FromArgb(255, 240, 148, 50), black = Color.FromArgb(255, 52, 42, 40);
                if (body)
                {
                    Patch(g, orange, In(r.Trunk, 0.17f, 0.2f), r.Trunk.Width * 0.22f, r.Trunk.Height * 0.42f);
                    Patch(g, black, In(r.Trunk, 0.52f, 0.04f), r.Trunk.Width * 0.18f, r.Trunk.Height * 0.36f);
                    Patch(g, orange, In(r.Trunk, 0.6f, 0.68f), r.Trunk.Width * 0.12f, r.Trunk.Height * 0.22f);
                }
                if (r.Tail != null)
                {
                    Streak(g, black, 14, r.Tail);
                    Spot(g, orange, r.Tail[1], 8, 8);
                }
                if (head)
                {
                    Patch(g, black, Between(r.Ears[0], r.Face, 0.18f), 9, 9);
                    Patch(g, orange, Between(r.Ears[1], r.Face, 0.18f), 9, 9);
                }
            }
            else if (c.Pattern == Pattern.Stripes || c.Pattern == Pattern.Spots)
            {
                if (r.Tail != null && !c.Dog) Rings(g, c.Dark, r.Tail);
                if (r.Tail != null && c.Dog) foreach (var at in r.Tail) Spot(g, c.Dark, at, 2.4f, 2.4f);
                if (head && c.Dog) Spot(g, c.Dark, Between(r.Ears[1], r.Face, 0.4f), 3, 2.6f);
                if (body && c.Pattern == Pattern.Stripes)
                    for (int i = 0; i < 4; i++)
                    {
                        float u = 0.12f + 0.2f * i;
                        Streak(g, c.Dark, 3, In(r.Trunk, u, -0.2f), In(r.Trunk, u + 0.07f, 0.22f), In(r.Trunk, u + 0.05f, 0.52f));
                    }
                if (body && c.Pattern == Pattern.Spots)
                    foreach (var at in new[] { P(0.12, 0.25), P(0.3, 0.12), P(0.5, 0.22), P(0.7, 0.1), P(0.22, 0.52), P(0.42, 0.48), P(0.62, 0.55), P(0.1, 0.72), P(0.34, 0.78), P(0.8, 0.4) })
                    {
                        PointF spot = In(r.Trunk, at.X, at.Y);
                        Spot(g, c.Dark, spot, 2.9f, 2.4f);
                        if (!c.Dog) Spot(g, Color.FromArgb(255, 186, 114, 40), P(spot.X + 0.5, spot.Y + 0.3), 1.3f, 1.1f);
                    }
                if (head && c.Ears != Ears.Folded && !c.Dog)
                    for (int i = -1; i <= 1; i++)
                        Streak(g, c.Dark, 1.8f, onBrow(i * 3.6f, i == 0 ? -7 : -5), onBrow(i * 2.8f, 0));
                // A pale muzzle for them all; the askal also has a white bib and socks.
                if (!c.Dog) Bib(g, c.Belly, r, 8.5f);
                if (r.Paws != null && c.Name.StartsWith("Askal")) foreach (var paw in r.Paws) Spot(g, c.Belly, paw, 7, 6);
            }
            else if (c.Pattern == Pattern.Torbie) TorbieMarks(g, c, r, onBrow);
            else if (c.Pattern == Pattern.Smoky) SmokyMarks(g, c, r, onBrow);
            else if (c.Pattern == Pattern.Mask)
            {
                // A pug's dark face and furrowed brow.
                if (head)
                {
                    Patch(g, c.Dark, Between(r.Face, r.Muzzle, 0.8f), 9.5f, 7);
                    for (int i = 0; i < 2; i++)
                        Streak(g, Color.FromArgb(170, c.Dark), 1.1f, onBrow(-4 + i, -3 + i * 2.8f), onBrow(0, -4.5f + i * 2.8f), onBrow(4 - i, -3 + i * 2.8f));
                }
            }
            else if (c.Pattern == Pattern.Wrinkles)
            {
                var fold = Color.FromArgb(200, c.Dark);
                var pink = Color.FromArgb(255, 240, 138, 148);
                if (head)
                {
                    foreach (var ear in r.Ears)
                    {
                        PointF tip = P(ear.X + EarShift(c, r, ear).X, ear.Y + EarShift(c, r, ear).Y);
                        Streak(g, pink, 4.2f, Between(tip, r.Face, 0.14f), Between(tip, r.Face, 0.34f));
                    }
                    for (int i = 0; i < 3; i++)
                        Streak(g, fold, 0.9f, onBrow(-4 + i, -4 + i * 2.6f), onBrow(0, -5 + i * 2.6f), onBrow(4 - i, -4 + i * 2.6f));
                }
                if (body)
                {
                    Streak(g, fold, 0.9f, In(r.Trunk, 0.2f, 0.3f), In(r.Trunk, 0.28f, 0.55f), In(r.Trunk, 0.23f, 0.75f));
                    Streak(g, fold, 0.9f, In(r.Trunk, 0.32f, 0.35f), In(r.Trunk, 0.38f, 0.55f), In(r.Trunk, 0.34f, 0.68f));
                }
                if (chest)
                    for (int i = 0; i < 2; i++)
                        Streak(g, fold, 0.9f, P(r.Chest.X - 5, r.Chest.Y - 4 + i * 4), P(r.Chest.X, r.Chest.Y - 2 + i * 4), P(r.Chest.X + 5, r.Chest.Y - 4 + i * 4));
            }

            // The white blaze up a shih tzu's face, and a poodle's curls.
            if (c.Tuft == Tuft.Bow && head) Streak(g, c.Belly, 5, Crown(r), r.Muzzle);
            if (c.Tuft == Tuft.Curls && body)
                for (int i = 0; i < 24; i++)
                    Curl(g, c.Dark, In(r.Trunk, 0.08f + 0.17f * (i % 6) + (i / 6 % 2) * 0.08f, 0.14f + 0.24f * (i / 6)));
            // The pink inside a chihuahua's big ears.
            if (c.Dog && c.Ears == Ears.Big && head)
                foreach (var ear in r.Ears)
                {
                    PointF tip = P(ear.X + EarShift(c, r, ear).X, ear.Y + EarShift(c, r, ear).Y);
                    Streak(g, Color.FromArgb(230, 240, 150, 160), 4, Between(tip, r.Face, 0.14f), Between(tip, r.Face, 0.36f));
                }

            if (c.Tuft == Tuft.Shaggy)
            {
                Color light = Color.FromArgb(215, Blend(c.Fur, c.Belly, 0.45f)), gold = Color.FromArgb(100, c.Belly), deep = Color.FromArgb(165, c.Dark);
                if (r.Paws != null) foreach (var paw in r.Paws) Smudge(g, Color.FromArgb(150, c.Dark), paw, 8, 6.5f);
                if (head) Smudge(g, Color.FromArgb(175, c.Dark), P(r.Profile ? r.Face.X + 1 : r.Muzzle.X, r.Face.Y + 2), 14, 12);
                if (body)
                    for (int i = 0; i < 24; i++)
                    {
                        int column = i % 6, row = i / 6;
                        PointF at = In(r.Trunk, 0.02f + 0.18f * column + 0.09f * (row % 2), 0.25f * row - 0.04f + 0.04f * (column % 2));
                        float lean = column < 3 ? -2 : 2;
                        Color shade = (column + 2 * row) % 3 == 0 ? light : (column + 2 * row) % 3 == 1 ? deep : gold;
                        if (head && Math.Abs(at.X - r.Muzzle.X) < 13 && at.Y < r.Muzzle.Y + 11) continue; // Kept clear round the mouth.
                        Lock(g, shade, at, P(at.X + lean * 1.3, at.Y + 5), P(at.X + lean * 0.3, at.Y + 10), shade == gold ? 1.8f : 3.4f);
                    }
                if (chest)
                    for (int i = -3; i <= 3; i++)
                    {
                        PointF at = P(r.Chest.X + i * 3.4, r.Chest.Y + 1 + Math.Abs(i));
                        Lock(g, i % 2 == 0 ? light : deep, at, P(at.X + i * 1.3, at.Y + 6), P(at.X + i * 0.7, at.Y + 12 + (i % 2 == 0 ? 2 : 0)), 3.6f);
                    }
                if (r.Tail != null)
                    foreach (var at in r.Tail) Lock(g, light, at, P(at.X + 3, at.Y - 2), P(at.X + 7, at.Y + 1), 3);
            }

            // A paler ruff for the long-haired cats.
            else if (c.Fluff > 2) Bib(g, c.Belly, r, 9.5f);
            if (c.Fluff > 0 && c.Fluff <= 2 && head && !c.Dog) Smudge(g, Color.FromArgb(170, c.Belly), r.Muzzle, 9, 6.5f);
            if (r.Back) BackMarks(g, c, r);

            // The flap of a folded ear, tipped forward over the top of the head.
            if (c.Ears == Ears.Folded && head)
                foreach (var ear in r.Ears)
                {
                    PointF top = P(ear.X, ear.Y + 6);
                    var flap = new[] { P(top.X - 6, top.Y + 0.5), P(top.X, top.Y - 2), P(top.X + 6, top.Y + 0.5), P(top.X + 2, top.Y + 6.5) };
                    using (var b = new SolidBrush(c.Dark)) g.FillClosedCurve(b, flap, FillMode.Winding, 0.35f);
                }
        }

        // The eye of a head seen side on. The cats drawn from photos show both, so that neither looks as if she has lost one.
        static void SideEye(Graphics g, Coat c, float x, float y, float w, float h)
        {
            if (!FromPhotos(c)) { Ring(g, c, x, y, w, h, false); return; }
            Ring(g, c, x - 8, y, w + 1, h, false);
            Ring(g, c, x + 2.4f, y - 0.5f, w - 0.2f, h - 0.2f, false);
        }

        // The pair of eyes for a face centred on (x, y).
        static void Eyes(Graphics g, Coat c, float x, float y, bool closed)
        {
            if (c.Tuft == Tuft.Shaggy)
            {
                Ring(g, c, x - 7, y + 1.6f, 5.2f, 5.4f, closed);
                Ring(g, c, x + 6, y + 1.4f, 5.2f, 5.4f, closed);
                return;
            }
            Ring(g, c, x - 6, y + 1, 4.6f, 5.6f, closed);
            Ring(g, c, x + 4, y + 0.4f, 5.4f, 5.6f, closed);
        }

        // Thin lines that hint at legs inside the silhouette.
        static void Crease(Graphics g, Coat c, params PointF[] pts)
        {
            if (pass != 2 || c.Tuft == Tuft.Shaggy) return; // Long hair hides them.
            Color soft = FromPhotos(c) ? Color.FromArgb(120, c.Dark) : Color.FromArgb(170, c.Belly);
            using (var p = new Pen(c.Fur.GetBrightness() < 0.35f ? Color.FromArgb(120, 150, 150, 160) : soft, 0.8f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawCurve(p, pts);
            }
        }

        // Walking: one smooth side-on shape on short rounded legs, tail up.
        static void Walking(Graphics g, double t, Coat c)
        {
            double phase = t * 11;
            float bob = (float)Math.Abs(Math.Sin(phase)) * 1.2f;
            float wag = Wag(c, t, 5, 2);
            var rig = new Rig
            {
                Profile = true, Pant = true,
                Ears = new[] { P(51.3, 8.3 - bob), P(66.2, 11.2 - bob) }, Face = P(64, 30 - bob), Muzzle = P(68, 39 - bob), Chest = P(62, 49 - bob),
                Tail = new[] { P(19, 44), P(12.5, 35), P(12 + wag * 0.6, 27), P(13.5 + wag, 22.5) },
                Trunk = new RectangleF(15, 29 - bob, 48, 25), Paws = new PointF[2]
            };
            for (int i = 0; i < 2; i++)
            {
                double step = phase + i * Math.PI;
                rig.Paws[i] = P((i == 0 ? 25 : 52) + Math.Sin(step) * 3, 58 - Math.Max(0, Math.Cos(step)) * 3);
            }
            bool stump = c.NoLeftBackFoot && mirrored;
            if (stump) rig.Paws[0] = PointF.Empty;
            FarStump(g, c, P(34, 47 - bob), P(39 - Math.Sin(phase) * 2, 54 - bob));
            using (var cat = new Silhouette(c, rig))
            {
                for (int i = 0; i < 2; i++)
                {
                    double step = phase + i * Math.PI;
                    float swing = (float)Math.Sin(step) * 3;
                    float lift = (float)Math.Max(0, Math.Cos(step)) * 3;
                    float hip = i == 0 ? 25 : 52;
                    if (i == 0 && stump) cat.Stroke(10.5f, P(hip, 45 - bob), P(hip + swing - 1, 52.5 - lift));
                    else cat.Leg(hip, 45 - bob, hip + swing - 1, 57 - lift);
                }
                float y = -bob;
                cat.Contour(
                    // Ears, round face and chest.
                    new[] { P(51, 8 + y), P(53.5f, 10 + y), P(57, 16 + y), P(60.5f, 16.5f + y), P(65, 11 + y), P(67.5f, 11.5f + y), P(69.5f, 18 + y), P(71.5f, 27 + y), P(72, 35 + y), P(68.5f, 41 + y), P(64, 43.5f + y), P(63, 49 + y), P(59, 53.5f + y) },
                    // Round belly and rump.
                    new[] { P(59, 53.5f + y), P(47, 54.5f + y), P(33, 54.5f + y), P(22, 53 + y), P(16, 47 + y) },
                    // The fat tail, up one side and down the other, then along the back to the ear.
                    new[] { P(16, 47 + y), P(11, 40), P(8.5f + wag * 0.4f, 31), P(10 + wag, 23) },
                    new[] { P(10 + wag, 23), P(13.5f + wag, 19.8f), P(17 + wag, 23), P(17 + wag * 0.4f, 30), P(19.5f, 33), P(27, 30.5f + y), P(36, 29.5f + y), P(42, 29 + y), P(43.5f, 24 + y), P(45, 17 + y), P(47.5f, 11 + y), P(51, 8 + y) });
                cat.Draw(g, c.Fur, Color.Transparent);
            }
            SideEye(g, c, 66, 30 - bob, 3.8f, 6);
        }

        // Running: a gallop. The body stretches out, then gathers its legs underneath.
        static void Running(Graphics g, double t, Coat c)
        {
            double phase = t * 11;
            {
                double cycle = Math.Sin(phase);
                float e = (float)(cycle + 1) / 2; // 1 = stretched out, 0 = gathered.
                float lift = (float)Math.Max(0, cycle) * 4;
                float rump = 28 - 8 * e, chest = 48 + 5 * e, arch = (1 - e) * 7;
                float wag = (float)Math.Sin(phase + 1.5) * 3;

                float x = chest - 1, y = 33 - lift;
                var rig = new Rig
                {
                    Profile = true, Pant = true,
                    Ears = new[] { P(x - 14.5, y - 13), P(x - 4, y - 18.5) }, Face = P(x + 5, y), Muzzle = P(x + 11, y + 4), Chest = P(chest, 47 - lift),
                    Tail = new[] { P(rump + 2, 42 - lift), P(rump - 7, 37 - lift + wag), P(rump - 15, 35 - lift - wag) },
                    Trunk = new RectangleF(rump - 4, 32 - lift - arch / 2, chest - rump + 8, 22), Paws = new PointF[2]
                };
                var farRig = new Rig { Paws = new PointF[2] };
                // Both pairs of legs: hip or shoulder, then the tip of the paw.
                var reach = new PointF[2][];
                for (int i = 0; i < 2; i++)
                {
                    // The far pair of legs trails the near pair a little.
                    float f = (float)(Math.Sin(phase - (i == 0 ? 0.6 : 0)) + 1) / 2;
                    float shift = i == 0 ? 3 : 0;
                    reach[i] = new[] { P(rump + 5 + shift, 45 - lift), P(rump + 13 - 25 * f + shift, 58 - lift - 4 * f),
                                       P(chest - 4 - shift, 44 - lift), P(chest - 9 + 22 * f - shift, 58 - lift - 6 * f) };
                    var paws = i == 0 ? farRig.Paws : rig.Paws;
                    for (int leg = 0; leg < 2; leg++)
                        paws[leg] = leg == 0 && c.NoLeftBackFoot && (i == 1) == mirrored ? PointF.Empty
                                  : PawAt(reach[i][leg * 2].X, reach[i][leg * 2].Y, reach[i][leg * 2 + 1].X, reach[i][leg * 2 + 1].Y);
                }
                using (var far = new Silhouette(c, farRig))
                using (var near = new Silhouette(c, rig))
                {

                near.Oval(rump - 4, 32 - lift - arch / 2, chest - rump + 8, 22);
                near.Stroke(9.5f, P(rump + 2, 42 - lift), P(rump - 7, 37 - lift + wag), P(rump - 15, 35 - lift - wag));
                near.Shape(P(rump, 40 - lift), P(rump + 5, 32 - lift - arch), P(chest - 14, 36 - lift - arch), P(chest - 4, 32 - lift),
                           P(chest + 5, 33 - lift), P(chest + 5, 45 - lift), P(chest - 2, 48 - lift),
                           P(chest - 12, 50 - lift), P(rump + 12, 47 - lift - arch / 2), P(rump + 5, 49 - lift),
                           P(rump - 3, 51 - lift), P(rump - 4, 43 - lift), P(rump, 40 - lift));
                for (int i = 0; i < 2; i++)
                {
                    var legs = i == 0 ? far : near;
                    for (int leg = 0; leg < 4; leg += 2)
                        if (leg == 0 && c.NoLeftBackFoot && (i == 1) == mirrored) legs.Stroke(10.5f, reach[i][0], Between(reach[i][0], reach[i][1], 0.55f));
                        else legs.Limb(reach[i][leg].X, reach[i][leg].Y, reach[i][leg + 1].X, reach[i][leg + 1].Y);
                }
                // Head low and forward, ears swept back.
                near.Oval(x - 11, y - 11, 25, 23);
                near.Oval(x + 3, y - 1, 12, 9);
                near.Shape(P(x - 8, y + 1), P(x - 10, y - 4), P(x - 16, y - 12), P(x - 15, y - 14),
                           P(x - 10, y - 13), P(x - 4, y - 10), P(x - 1, y - 7),
                           P(x - 3, y - 4), P(x - 6, y - 1), P(x - 8, y + 1));
                near.Shape(P(x - 2, y - 7), P(x - 2, y - 12), P(x - 5, y - 18), P(x - 3, y - 19),
                           P(x + 1, y - 17), P(x + 6, y - 12), P(x + 8, y - 6),
                           P(x + 5, y - 5), P(x + 1, y - 6), P(x - 2, y - 7));
                far.Draw(g, c.Fur, Edge(c));
                near.Draw(g, c.Fur, Edge(c));
                }
            }
            double p2 = Math.Sin(t * 11);
            SideEye(g, c, 48 + 5 * (float)(p2 + 1) / 2 + 5, 32 - (float)Math.Max(0, p2) * 4, 3.4f, 5.2f);
        }

        static bool DarkFace(Coat c) { return c.Fur.GetBrightness() < 0.35f || c.Pattern == Pattern.Points; }

        static float Tension(Coat c) { return c.Tuft == Tuft.Shaggy ? 0.25f : 0.6f; }

        static float Mix(float from, float to, float k) { return from + (to - from) * k; }

        static Color Blend(Color from, Color to, float k)
        {
            return Color.FromArgb(255, (int)Mix(from.R, to.R, k), (int)Mix(from.G, to.G, k), (int)Mix(from.B, to.B, k));
        }

        // An eye about w by h, centred on (x, y): gold with a dark pupil and a glint.
        static void Ring(Graphics g, Coat c, float x, float y, float w, float h, bool closed)
        {
            if (pass != 2) return;
            var gold = c.Eye;
            var ink = Color.FromArgb(255, 45, 26, 18);
            w *= 1.25f * c.EyeSize;
            h *= 1.2f * c.EyeSize;
            if (c.Brows) Spot(g, c.Belly, P(x, y - h / 2 - 2), w * 0.34f, 1.3f);
            if (closed)
            {
                using (var p = new Pen(DarkFace(c) ? (c.Pattern == Pattern.Points ? c.Belly : gold) : ink, 1.4f))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    g.DrawArc(p, x - w / 2, y - h / 4, w, h / 2, 15, 150);
                }
                return;
            }
            using (var b = new SolidBrush(gold)) g.FillEllipse(b, x - w / 2, y - h / 2, w, h);
            using (var p = new Pen(ink, Math.Min(0.7f, w * 0.14f))) g.DrawEllipse(p, x - w / 2, y - h / 2, w, h);
            using (var b = new SolidBrush(ink)) g.FillEllipse(b, x - w * 0.31f, y - h * 0.34f, w * 0.62f, h * 0.68f);
            float shine = c.Tuft == Tuft.Shaggy ? 0.32f : 0.22f; // A puppy's eyes catch more light.
            if (w > 3) g.FillEllipse(Brushes.White, x - w * (shine - 0.22f) / 2, y - h * (shine + 0.04f), w * shine, w * shine);
            if (w > 3 && c.Tuft == Tuft.Shaggy) g.FillEllipse(Brushes.White, x - w * 0.24f, y + h * 0.08f, w * 0.15f, w * 0.15f);
        }

        // Just stopped: side on, head turned towards you, tail up.
        static void Standing(Graphics g, double t, Coat c)
        {
            float wag = Wag(c, t, 3, 2.2f);
            var rig = new Rig
            {
                Profile = true, Pant = true,
                Ears = new[] { P(48.5, 9.7), P(62.5, 9.3) }, Face = P(61, 30), Muzzle = P(64, 39), Chest = P(59, 49),
                Paws = new[] { P(58, 59), P(31, 59) }, Trunk = new RectangleF(16, 31, 45, 27),
                Tail = new[] { P(19, 49), P(12, 39), P(11 + wag * 0.6, 31), P(12 + wag, 26.5) }
            };
            bool stump = c.NoLeftBackFoot && mirrored;
            if (stump) rig.Paws[1] = PointF.Empty;
            FarStump(g, c, P(38, 49), P(42.5, 54.5));
            using (var cat = new Silhouette(c, rig))
            {
                cat.Contour(
                    // Rounded ear on the face side, down the chubby cheek and chest to the front paw.
                    new[] { P(62, 9), P(64.5, 11), P(68, 18), P(70, 27), P(70.5, 35), P(68, 41), P(63.5, 43.5), P(64, 50), P(63.5, 55), P(65.5, 58.5), P(63, 61.5), P(53, 61.8), P(49, 57.5) },
                    // Belly, back paw and rump.
                    stump ? new[] { P(49, 57.5), P(44, 55.5), P(39.5, 55), P(37.5, 58.5), P(33, 59.5), P(28.5, 58), P(27, 55), P(19, 54.5), P(15.5, 52) }
                          : new[] { P(49, 57.5), P(44, 55.5), P(39, 57), P(36, 61), P(26, 61.5), P(19, 58), P(15.5, 52) },
                    // Under side of the fat tail, out to the tip.
                    new[] { P(15.5, 52), P(10, 45), P(7.5 + wag * 0.4, 36), P(8.5 + wag, 27) },
                    // Round tip, down to the rump, along the back to the far ear.
                    new[] { P(8.5 + wag, 27), P(12 + wag, 23.8), P(15.5 + wag, 27), P(15.5 + wag * 0.4, 35), P(18, 39), P(24, 34.5), P(33, 32), P(40, 31), P(42, 26), P(43, 19), P(45.5, 12), P(48.5, 9.5) },
                    // Between the ears.
                    new[] { P(48.5, 9.5), P(51, 11.5), P(54, 16.5), P(56.5, 17.5), P(59.5, 12.5), P(62, 9) });
                cat.Draw(g, c.Fur, Color.Transparent);
            }
            Crease(g, c, P(42, 35), P(46, 40), P(45.5, 45));
            Crease(g, c, P(55.5, 48), P(55, 54), P(56.5, 59));
            bool blink = t % 3.5 > 1.1 && t % 3.5 < 1.22;
            Ring(g, c, 58, 29, 5.2f, 6, blink);
            Ring(g, c, 67.5f, 28.3f, FromPhotos(c) ? 3.8f : 2.6f, FromPhotos(c) ? 5.8f : 5.2f, blink);
        }

        // Sitting upright, looking at you, tail laid along the ground. Also used for meowing.
        static void Sitting(Graphics g, Pose pose, double t, Coat c)
        {
            // The tail comes down from the standing position as the cat sits.
            float k = pose == Pose.Sit ? (float)Math.Min(1, t / 0.35) : 1;
            float flick = Wag(c, t, 2.2, 1.4f);
            var upper = P(Mix(62, 67, k), Mix(46, 54, k));
            var bend = P(Mix(65, 73, k), Mix(36, 54 + flick * 0.4f, k));
            var tip = P(Mix(69, 77, k), Mix(33, 54.5f + flick, k));
            var round = P(Mix(72, 78, k), Mix(36, 58.5f + flick, k));
            var under = P(Mix(68, 72, k), Mix(46, 61.5f, k));
            // Licking, playing and knocking things over take a front paw off the floor.
            bool lifted = pose == Pose.Lick || pose == Pose.Play || pose == Pose.Knock;
            var rig = new Rig
            {
                Pant = pose != Pose.Meow && pose != Pose.Lick && pose != Pose.Scratch, Bark = pose == Pose.Meow,
                Ears = new[] { P(29.3, 10), P(51.5, 9.2) }, Face = P(39.5, 29), Muzzle = P(39, 38), Chest = P(42, 49),
                Paws = new[] { lifted ? Away : P(34, 59.5), P(48, 59.5) }, Trunk = new RectangleF(21, 40, 40, 22),
                Tail = new[] { Between(upper, under, 0.5f), Between(bend, Between(under, round, 0.5f), 0.5f), Between(tip, round, 0.5f) }
            };
            using (var cat = new Silhouette(c, rig))
            {
                cat.Contour(
                    // Right ear, chubby cheek, the round haunch, then the top of the tail.
                    new[] { P(51, 9), P(53.5, 11), P(57, 18), P(58.5, 27), P(57.5, 35), P(55.5, 39), P(60.5, 44), P(64, 50), P(63.5, 54), upper, bend },
                    new[] { bend, tip, round, under },
                    // Under the tail, along the wide base and up the round side to the left ear.
                    new[] { under, P(Mix(62, 63, k), Mix(55, 61.5f, k)), P(50, 61.5), P(40, 62), P(28, 61.5), P(21.5, 58), P(20.5, 51), P(23.5, 43), P(26.5, 38), P(23.5, 31), P(23, 22), P(25, 15), P(28, 10.5), P(30.5, 10) },
                    // Between the ears.
                    new[] { P(30.5, 10), P(33, 11.5), P(36.5, 16.5), P(40.5, 18), P(44.5, 16.5), P(48, 11), P(51, 9) });
                cat.Draw(g, c.Fur, Color.Transparent);
            }
            if (!lifted) Crease(g, c, P(33, 44), P(30.5, 51), P(30, 59));
            Crease(g, c, P(40, 47), P(41, 54), P(39.5, 60));

            bool blink = t % 3.5 > 1.5 && t % 3.5 < 1.65;
            bool shut = pose == Pose.Meow || pose == Pose.Lick || pose == Pose.Scratch || (pose == Pose.Knock && t > 2.8) || blink;
            Ring(g, c, 32.5f, 29, 4.8f, 6, shut);
            Ring(g, c, 44, 28.5f, 5.6f, 6, shut);
            if (pose == Pose.Meow && !c.Dog)
            {
                float drop = FromPhotos(c) ? 3 : 0; // Below the nose, on a face that has one.
                using (var b = new SolidBrush(Line)) g.FillEllipse(b, 35.5f, 33.5f + drop, 5.5f, 6);
                using (var b = new SolidBrush(Pink)) g.FillEllipse(b, 36.5f, 36.5f + drop, 3.5f, 2.6f);
            }
            if (pose == Pose.Lick) Licking(g, t, c);
            else if (pose == Pose.Scratch) Scratching(g, t, c);
            else if (pose == Pose.Play) Playing(g, t, c);
            else if (pose == Pose.Knock) Knocking(g, t, c);
        }

        static readonly PointF Away = new PointF(-60, -60); // A paw that is busy elsewhere leaves no mark on the floor.

        // A limb held out in front of the pet, rimmed so that it shows against it. "second" takes the other paw's colour.
        static void Reach(Graphics g, Coat c, PointF from, PointF to, bool toes = true, bool second = false)
        {
            PointF paw = PawAt(from.X, from.Y, to.X, to.Y);
            using (var arm = new Silhouette(c, new Rig { Paws = second ? new[] { Away, paw } : new[] { paw } }))
            {
                arm.Stroke(9.5f, from, paw);
                arm.Oval(paw.X - 6, paw.Y - 6, 12, 12);
                if (pass == 2) arm.Outline(g, Edge(c), 1.4f + c.Fluff);
                arm.Draw(g, c.Fur, Color.Transparent);
            }
            if (pass != 2 || !toes) return;
            float length = (float)Distance(from, to), x = (to.X - from.X) / length, y = (to.Y - from.Y) / length;
            for (int side = -1; side <= 1; side += 2)
                Streak(g, Color.FromArgb(150, Line), 0.7f, P(paw.X + x * 2.6 - y * side * 2, paw.Y + y * 2.6 + x * side * 2),
                                                         P(paw.X + x * 5.4 - y * side * 1.8, paw.Y + y * 5.4 + x * side * 1.8));
        }

        // The underside of a raised paw.
        static void Beans(Graphics g, PointF at)
        {
            if (pass != 2) return;
            var pink = Color.FromArgb(255, 232, 150, 150);
            Spot(g, pink, P(at.X, at.Y + 1), 2.3f, 1.9f);
            for (int i = -1; i <= 1; i++) Spot(g, pink, P(at.X + i * 2.6, at.Y - 1.9 + Math.Abs(i) * 0.7), 1, 1);
        }

        // Washing: a paw up to the mouth, the tongue going over it.
        static void Licking(Graphics g, double t, Coat c)
        {
            float lap = (float)Math.Max(0, Math.Sin(t * 9));
            PointF from = P(28, 54), tip = P(35.5, 41.5 - lap * 2);
            Reach(g, c, from, tip, false);
            Beans(g, PawAt(from.X, from.Y, tip.X, tip.Y));
            if (pass != 2 || lap < 0.2f) return;
            Spot(g, Pink, P(39, 39 + lap * 1.2), 2.4f, 1.6f + lap * 1.6f);
            Streak(g, Color.FromArgb(150, 170, 60, 80), 0.6f, P(39, 39), P(39, 40.5 + lap * 1.5));
        }

        // A hind foot up behind the ear, going fast.
        static void Scratching(Graphics g, double t, Coat c)
        {
            float kick = (float)Math.Sin(t * 30);
            PointF hip = P(27, 56), knee = P(12, 50), foot = P(21.5 + kick * 1.5, 34 + kick * 3);
            using (var leg = new Silhouette(c, new Rig { Paws = new[] { Away, foot } }))
            {
                leg.Stroke(9, hip, knee, foot);
                leg.Oval(foot.X - 6, foot.Y - 6, 12, 12);
                if (pass == 2) leg.Outline(g, Edge(c), 1.6f + c.Fluff);
                leg.Draw(g, c.Fur, Color.Transparent);
            }
            Beans(g, foot);
            if (pass != 2) return;
            using (var p = new Pen(Color.FromArgb(kick > 0 ? 255 : 90, Line), 1.3f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                for (int i = 0; i < 3; i++) g.DrawLine(p, 13 - i * 1.5f, 24 + i * 6, 7 - i * 1.5f, 22 + i * 7);
            }
        }

        // Things on the floor get the same white border as the pet.
        static void Prop(Graphics g, GraphicsPath shape, Color fill, Color line)
        {
            if (pass == 2)
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, shape);
                using (var p = new Pen(line, 0.9f)) g.DrawPath(p, shape);
            }
            else if (Sticker)
                using (var p = new Pen(pass == 0 ? Color.FromArgb(255, 216, 216, 212) : Color.FromArgb(255, 250, 250, 246), pass == 0 ? 4.9f : 4.2f))
                {
                    p.LineJoin = LineJoin.Round;
                    g.DrawPath(p, shape);
                }
        }

        // A ball to bat about: yarn for a cat, a tennis ball that bounces for a dog.
        static void Playing(Graphics g, double t, Coat c)
        {
            float x = 9 + (float)Math.Sin(t * 3.5) * 4;
            float y = c.Dog ? 54 - (float)Math.Abs(Math.Sin(t * 4.5)) * 16 : 53.5f;
            var yarn = Color.FromArgb(255, 226, 86, 112);
            var deep = Color.FromArgb(255, 160, 40, 70);
            if (!c.Dog && pass == 2) Streak(g, yarn, 1.2f, P(x + 2, 60), P(x + 8, 62), P(x + 13, 60), P(x + 20, 61.5));
            using (var ball = new GraphicsPath())
            {
                float r = c.Dog ? 6 : 7;
                ball.AddEllipse(x - r, y - r, r * 2, r * 2);
                Prop(g, ball, c.Dog ? Color.FromArgb(255, 202, 224, 62) : yarn, c.Dog ? Color.FromArgb(255, 130, 150, 30) : deep);
            }
            if (pass == 2)
            {
                var state = g.Save();
                g.TranslateTransform(x, y);
                g.RotateTransform(x * 14); // It turns as it rolls.
                using (var p = new Pen(c.Dog ? Color.White : deep, c.Dog ? 1.3f : 0.8f))
                    if (c.Dog) { g.DrawArc(p, -10, -5, 10, 10, -62, 124); g.DrawArc(p, 0, -5, 10, 10, 118, 124); }
                    else { g.DrawArc(p, -6.5f, -3.5f, 13, 8, 10, 160); g.DrawArc(p, -3.5f, -6.5f, 8, 13, 100, 160); g.DrawArc(p, -4.5f, -4.5f, 9, 9, 200, 120); }
                g.Restore(state);
            }
            Reach(g, c, P(33, 46), P(x + 8.5, 52 - Math.Max(0, Math.Sin(t * 7)) * 5));
        }

        // A glass of water, a paw, and what happens next.
        static void Knocking(Graphics g, double t, Coat c)
        {
            float tipped = (float)Math.Max(0, Math.Min(1, (t - 1.5) / 0.45)); // 0 standing, 1 flat.
            float spill = (float)Math.Max(0, Math.Min(1, (t - 1.95) / 0.7));
            var water = Color.FromArgb(215, 96, 172, 232);
            var rim = Color.FromArgb(255, 96, 128, 160);
            if (spill > 0)
                using (var puddle = new GraphicsPath())
                {
                    float rx = 3 + 8 * spill, ry = 1.2f + 2 * spill;
                    puddle.AddEllipse(10 - rx, 61.5f - ry, rx * 2, ry * 2);
                    Prop(g, puddle, water, rim);
                }
            var state = g.Save();
            g.TranslateTransform(12, 60);
            g.RotateTransform(-90 * tipped * tipped);
            using (var glass = new GraphicsPath())
            {
                glass.AddPolygon(new[] { P(-1, -14), P(8, -14), P(7, 0), P(0, 0) });
                Prop(g, glass, Color.FromArgb(255, 220, 238, 248), rim);
            }
            if (pass == 2)
            {
                if (tipped < 0.4f) using (var b = new SolidBrush(water)) g.FillPolygon(b, new[] { P(-0.4, -9), P(7.4, -9), P(6.6, -0.8), P(0.4, -0.8) });
                Streak(g, Color.White, 1, P(1.3, -12), P(1.8, -3));
            }
            g.Restore(state);
            if (pass == 2 && t > 1.95 && t < 2.45)
                for (int i = 0; i < 3; i++)
                    Spot(g, water, P(3 + i * 5, 52 - Math.Sin((t - 1.95) * 6.3) * (7 - i * 1.5)), 1.3f, 1.6f);

            // It reaches, pushes, and comes home looking as if nothing happened.
            PointF rest = P(33, 58.5), touch = P(20.5, 50), through = P(16.5, 54);
            PointF to = t < 1.5 ? Between(rest, touch, (float)Math.Max(0, Math.Min(1, (t - 0.7) / 0.6)))
                                : Between(touch, through, (float)Math.Min(1, (t - 1.5) / 0.2));
            Reach(g, c, P(33, 46), Between(to, rest, (float)Math.Max(0, Math.Min(1, (t - 2.4) / 0.5))));
        }

        // Stretching: chest down, rump and tail up, and a big yawn.
        static void Stretching(Graphics g, double t, Coat c)
        {
            float k = (float)Math.Min(1, t / 0.45);
            float up = Mix(8, 0, k), y = Mix(33, 40, k);
            bool yawn = t > 0.6 && t < 1.9;
            bool stump = c.NoLeftBackFoot && mirrored;
            var rig = new Rig
            {
                Profile = true,
                Tail = new[] { P(16, 39 + up), P(9, 30 + up), P(10, 19 + up), P(16, 15 + up) },
                Trunk = new RectangleF(13, 29 + up, 42, 29 - up),
                Paws = new[] { Away, stump ? Away : P(23, 59) }
            };
            FarStump(g, c, P(32, 46 + up), P(37, 54));
            using (var body = new Silhouette(c, rig))
            {
                body.Stroke(7.5f, rig.Tail);
                body.Oval(12, 29 + up, 27, 27 - up);
                body.Stroke(19, P(27, 43 + up), P(40, 47), P(50, 49));
                if (stump) body.Stroke(10.5f, P(23, 44 + up), P(23, 52));
                else body.Leg(23, 44 + up, 23, 57);
                body.Draw(g, c.Fur, Edge(c));
            }
            Crease(g, c, P(17, 46), P(27, 40 + up), P(35, 49));
            // Front paws stretched out, from under the chin.
            Reach(g, c, P(44, 51), P(Mix(54, 70, k), 56), true, true);
            Reach(g, c, P(46, 57), P(Mix(58, 77, k), 60.5f));
            var headRig = HeadRig(50, y);
            headRig.Bark = yawn && c.Dog;
            using (var head = new Silhouette(c, headRig))
            {
                HeadContour(head, 50, y);
                head.Draw(g, c.Fur, Edge(c));
            }
            Eyes(g, c, 50, y, yawn);
            if (yawn && !c.Dog && pass == 2)
            {
                float open = (float)Math.Sin((t - 0.6) / 1.3 * Math.PI), drop = FromPhotos(c) ? 2.5f : 0;
                using (var b = new SolidBrush(Line)) g.FillEllipse(b, 46.8f, y + 5 + drop, 6.4f, 1.5f + open * 6);
                using (var b = new SolidBrush(Pink)) g.FillEllipse(b, 48, y + 6 + drop + open * 3, 4, open * 2.8f);
            }
        }

        // Little lines where a paw hits, fanned around (x, y).
        static void Sparks(Graphics g, float x, float y)
        {
            if (pass != 2) return;
            using (var p = new Pen(Line, 1.5f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawLine(p, x + 3, y - 3, x + 7, y - 6);
                g.DrawLine(p, x + 4, y + 1, x + 9, y + 1);
                g.DrawLine(p, x - 1, y - 6, x - 0.5f, y - 10);
                g.DrawLine(p, x + 3, y + 4, x + 7, y + 5);
            }
        }

        // The sitting cat's head, centred on (x, y), for poses that put the head over a body.
        static void HeadContour(Silhouette s, float x, float y)
        {
            s.Contour(
                new[] { P(x + 9, y - 19), P(x + 11, y - 17), P(x + 13.5, y - 10), P(x + 14.5, y), P(x + 12.5, y + 8), P(x + 6, y + 13), P(x - 1, y + 14), P(x - 8, y + 12.5), P(x - 13, y + 6), P(x - 14.5, y - 4), P(x - 12.5, y - 12), P(x - 10.5, y - 17), P(x - 8.5, y - 18) },
                new[] { P(x - 8.5, y - 18), P(x - 6.5, y - 16.5), P(x - 3.5, y - 11), P(x - 0.5, y - 9), P(x + 2.5, y - 11), P(x + 5.5, y - 16.5), P(x + 7.5, y - 19), P(x + 9, y - 19) });
        }

        // Click: crouched with her tail up, she lifts a paw and smacks the pointer.
        static void Pouncing(Graphics g, double t, Coat c)
        {
            float wag = (float)Math.Sin(t * 12) * 2;
            bool down = t >= 0.13;
            float squash = down && t < 0.22 ? 1.5f : 0;
            var rig = new Rig
            {
                Profile = true,
                Ears = new[] { P(49.5, 14.2 + squash), P(64.5, 16.6 + squash) }, Face = P(63, 33 + squash), Muzzle = P(66, 42 + squash), Chest = P(59, 50),
                Paws = new[] { P(52, 58), P(29, 59) }, Trunk = new RectangleF(16, 30, 43, 28),
                Tail = new[] { P(19, 40), P(12, 32), P(11 + wag * 0.6, 23), P(13.5 + wag, 15.5) }
            };
            bool stump = c.NoLeftBackFoot && mirrored;
            if (stump) rig.Paws[1] = PointF.Empty;
            FarStump(g, c, P(36, 49), P(42, 54.5));
            // The smacking paw stays in front of the chin and clear of the face: up, over, down on the pointer.
            // A dog's snout sticks out further, so a dog holds it lower.
            PointF paw = t < 0.09 ? P(74, c.Dog ? 48 : 42.5) : !down ? P(73.5, c.Dog ? 51 : 49) : P(73, 55.5 + squash * 0.3);
            paw.X -= c.Fluff * 0.6f; // Long fur needs the room, or it is cut off at the picture edge.
            PointF root = P(56, 55);
            double length = Distance(root, paw), ux = (paw.X - root.X) / length, uy = (paw.Y - root.Y) / length;
            // A point so far along the arm and so far to one side of it, measured from the middle of the paw.
            Func<double, double, PointF> arm = (along, side) => P(paw.X + ux * along - uy * side, paw.Y + uy * along + ux * side);
            var hand = new[] { arm(-length * 0.55, 4.6), arm(-5, 4.8), arm(0, 6), arm(4.3, 4.3), arm(6, 0),
                               arm(4.3, -4.3), arm(0, -6), arm(-5, -4.8), arm(-length * 0.55, -4.6) };
            using (var cat = new Silhouette(c, rig))
            {
                cat.Leg(48, 47, 51, 57);
                // The arm is part of the body, so the coat runs onto it with no seam.
                cat.Stroke(9.5f, root, paw);
                float y = squash;
                cat.Contour(
                    // Ears, lowered round face and chest.
                    new[] { P(49, 14 + y), P(52, 16 + y), P(56, 22.5f + y), P(59, 23 + y), P(63, 17 + y), P(65.5f, 16.5f + y), P(68, 23 + y), P(71, 32 + y), P(71, 40 + y), P(67, 46 + y), P(61, 48.5f + y), P(55, 51), P(49, 57) },
                    // Belly and back foot.
                    stump ? new[] { P(49, 57), P(41, 56.5f), P(37, 56), P(35, 59), P(30.5f, 60), P(26.5f, 58.5f), P(25, 55.5f), P(17, 53.5f), P(15, 48), P(17, 42) }
                          : new[] { P(49, 57), P(41, 56.5f), P(36, 58), P(34, 61), P(24, 61.5f), P(17, 56), P(15, 48), P(17, 42) },
                    // Fat tail, then up over the round rump and along the back to the ear.
                    new[] { P(17, 42), P(10, 34), P(8 + wag * 0.4f, 25), P(10.5f + wag, 15) },
                    new[] { P(10.5f + wag, 15), P(14 + wag, 11.8f), P(17.5f + wag, 15), P(16 + wag * 0.4f, 24), P(18.5f, 30), P(26, 29), P(35, 30), P(41, 34 + y), P(43.5f, 32 + y), P(43, 25 + y), P(45, 17.5f + y), P(49, 14 + y) });
                cat.Draw(g, c.Fur, Color.Transparent);
            }
            // The paw on the end takes the coat's paw colour.
            using (var mitten = new Silhouette(c, new Rig { Paws = new[] { paw } }))
            {
                mitten.Oval(paw.X - 6, paw.Y - 6, 12, 12);
                mitten.Draw(g, c.Fur, Color.Transparent);
            }
            if (pass == 2)
            {
                // A line round the hand only, fading into the body before the shoulder, and two toes.
                using (var rim = new Pen(Edge(c), 1f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawCurve(rim, hand, 0.4f);
                for (int side = -1; side <= 1; side += 2)
                    Streak(g, Color.FromArgb(170, Line), 0.8f, arm(2.4, side * 2), arm(5.6, side * 1.9));
            }
            SideEye(g, c, 65.5f, 32 + squash, 3.8f, 6);
            if (down && t < 0.36) Sparks(g, 70, 54);
        }

        static void Spiral(Graphics g, Color ink, float x, float y, double spin)
        {
            var pts = new PointF[22];
            for (int i = 0; i < pts.Length; i++)
            {
                double a = spin + i * 0.6, r = 0.2 + i * 0.16;
                pts[i] = P(x + r * Math.Cos(a), y + r * Math.Sin(a));
            }
            using (var p = new Pen(ink, 1.1f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawCurve(p, pts);
            }
        }

        static void Star(Graphics g, float x, float y, float r)
        {
            var pts = new PointF[8];
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4, d = i % 2 == 0 ? r : r * 0.38;
                pts[i] = P(x + d * Math.Cos(a), y + d * Math.Sin(a));
            }
            using (var b = new SolidBrush(Color.FromArgb(255, 255, 196, 40))) g.FillPolygon(b, pts);
            using (var p = new Pen(Color.FromArgb(255, 190, 120, 20), 0.6f)) g.DrawPolygon(p, pts);
        }

        // Dizzy: flopped on her back, paws waving in the air, spiral eyes and circling stars.
        static void Dizzy(Graphics g, double t, Coat c)
        {
            float w = (float)Math.Sin(t * 7) * 2;
            var rig = new Rig
            {
                Paws = new[] { PawAt(23, 53, 11 + w, 38), PawAt(29, 51, 24 - w, 30), PawAt(36, 50, 39 + w, 28), PawAt(45, 52, 55 - w, 37) },
                Tail = new[] { P(20, 55), P(11, 57), P(6, 53 + w) }, Trunk = new RectangleF(14, 39, 43, 23)
            };
            if (c.NoLeftBackFoot) rig.Paws[0] = PointF.Empty;
            using (var cat = new Silhouette(c, rig))
            {
                cat.Stroke(6, P(20, 55), P(11, 57), P(6, 53 + w));
                if (c.NoLeftBackFoot) cat.Stroke(10.5f, P(23, 53), P(16 + w * 0.6, 44));
                else cat.Limb(23, 53, 11 + w, 38);
                cat.Limb(29, 51, 24 - w, 30);
                cat.Limb(36, 50, 39 + w, 28);
                cat.Limb(45, 52, 55 - w, 37);
                cat.Oval(14, 39, 43, 23);
                cat.Draw(g, c.Fur, Color.Transparent);
            }
            // Her head has flopped over, ears pointing away from her body.
            var state = g.Save();
            g.TranslateTransform(54, 46);
            g.RotateTransform(98 + w);
            var headRig = HeadRig(0, 0);
            headRig.Pant = true;
            using (var head = new Silhouette(c, headRig))
            {
                HeadContour(head, 0, 0);
                head.Draw(g, c.Fur, Color.Transparent);
            }
            if (pass == 2)
            {
                var ink = DarkFace(c) ? (c.Pattern == Pattern.Points ? c.Belly : c.Eye) : Color.FromArgb(255, 45, 26, 18);
                Spiral(g, ink, -5.5f, 2, t * 9);
                Spiral(g, ink, 5.5f, 2, t * 9 + 2);
            }
            g.Restore(state);
            if (pass != 2) return;
            for (int i = 0; i < 4; i++)
            {
                double a = t * 3.5 + i * Math.PI / 2;
                Star(g, (float)(56 + 17 * Math.Cos(a)), (float)(25 + 6 * Math.Sin(a)), 3.2f + (float)Math.Sin(a));
            }
        }

        // Getting drowsy: sinking into a loaf with heavy eyes.
        static void Lying(Graphics g, double t, Coat c)
        {
            float k = (float)Math.Min(1, t / 0.7);
            float y = Mix(33, 47, k);
            var rig = new Rig
            {
                Tail = new[] { P(22, 52), P(13, 56), P(24, 59), P(Mix(30, 40, k), 59) },
                Trunk = new RectangleF(Mix(20, 13, k), Mix(33, 36, k), Mix(36, 46, k), Mix(27, 24, k))
            };
            using (var body = new Silhouette(c, rig))
            using (var head = new Silhouette(c, HeadRig(46, y)))
            {
                body.Stroke(6.5f, P(22, 52), P(13, 56), P(24, 59), P(Mix(30, 40, k), 59));
                body.Oval(Mix(20, 13, k), Mix(33, 36, k), Mix(36, 46, k), Mix(27, 24, k));
                body.Draw(g, c.Fur, Edge(c));
                HeadContour(head, 46, y);
                head.Draw(g, c.Fur, Edge(c));
            }
            var state = g.Save();
            // Only the lower part of each eye shows while the lids droop.
            g.SetClip(new RectangleF(20, y - 5 + 5 * k, 52, 12), CombineMode.Intersect);
            Eyes(g, c, 46, y, false);
            g.Restore(state);
        }

        static void Sleeping(Graphics g, double t, Coat c)
        {
            float breathe = (float)Math.Sin(t * 2) * 1.2f;
            using (var cat = new Silhouette(c, new Rig { Trunk = new RectangleF(13, 35 - breathe, 46, 25 + breathe) }))
            {
                cat.Oval(13, 35 - breathe, 46, 25 + breathe);
                cat.Draw(g, c.Fur, Edge(c));
            }
            using (var head = new Silhouette(c, HeadRig(46, 48 - breathe * 0.4f)))
            {
                HeadContour(head, 46, 48 - breathe * 0.4f);
                head.Draw(g, c.Fur, Edge(c));
            }
            using (var tail = new Silhouette(c, new Rig { Tail = new[] { P(15, 50), P(21, 58), P(38, 59) } }))
            {
                tail.Stroke(6, P(15, 50), P(21, 58), P(38, 59));
                tail.Draw(g, c.Fur, Edge(c));
            }
            Eyes(g, c, 46, 48 - breathe * 0.4f, true);
        }

        public const double RollSeconds = 2.6;

        // Ducks her head, tips over into a ball, wriggles belly up, then sits with her back
        // turned and looks round over her shoulder.
        static void Rolling(Graphics g, double t, Coat c)
        {
            if (t < 0.35) Ducking(g, (float)(t / 0.35), c);
            else if (t < 0.95) Tucked(g, (float)((t - 0.35) / 0.6), t, c);
            else if (t < 1.65) BellyUp(g, (float)((t - 0.95) / 0.7), t, c);
            else TurnedAway(g, t, c);
        }

        // A head of its own, tipped by "turn" degrees about its middle.
        static void LooseHead(Graphics g, Coat c, PointF at, float turn, bool closed, bool back = false, bool pant = false)
        {
            var state = g.Save();
            g.TranslateTransform(at.X, at.Y);
            g.RotateTransform(turn);
            g.TranslateTransform(-at.X, -at.Y);
            var rig = HeadRig(at.X, at.Y);
            rig.Back = back;
            rig.Pant = pant;
            using (var head = new Silhouette(c, rig))
            {
                HeadContour(head, at.X, at.Y);
                if (pass == 2) head.Outline(g, Edge(c), 1.4f + c.Fluff);
                head.Draw(g, c.Fur, Color.Transparent);
            }
            if (!back) Eyes(g, c, at.X, at.Y, closed);
            g.Restore(state);
        }

        static void Ducking(Graphics g, float k, Coat c)
        {
            var rig = new Rig
            {
                Trunk = new RectangleF(21, 37, 38, 25), Chest = P(40, 50), Paws = new[] { P(32, 59), P(48, 59) },
                Tail = new[] { P(52, 57), P(62, 58), P(69, 53) }
            };
            using (var body = new Silhouette(c, rig))
            {
                body.Stroke(7.5f, rig.Tail);
                body.Oval(21, 37, 38, 25);
                body.Leg(32, 46, 32, 57);
                body.Leg(48, 46, 48, 57);
                body.Draw(g, c.Fur, Edge(c));
            }
            Crease(g, c, P(37, 48), P(38, 55), P(37, 60));
            Crease(g, c, P(43, 48), P(42, 55), P(43, 60));
            float low = c.Tuft == Tuft.Shaggy ? 33 : 41; // Long hair hangs further.
            LooseHead(g, c, P(Mix(39.5f, 30, k), Mix(29, low, k)), -55 * k, k > 0.2f);
        }

        // Curled into a ball with its back to us, the tail up, going over to the side.
        static void Tucked(Graphics g, float k, double t, Coat c)
        {
            float x = Mix(38, 30, k), flick = (float)Math.Sin(t * 14) * 3;
            var state = g.Save();
            if (c.Tuft == Tuft.Shaggy) g.TranslateTransform(0, -3);
            g.TranslateTransform(x, 46);
            g.RotateTransform(-38 * k);
            g.TranslateTransform(-x, -46);
            var rig = new Rig
            {
                Profile = true, Back = true, Trunk = new RectangleF(x - 18, 30, 36, 32),
                Tail = new[] { P(x + 5, 35), P(x + 13, 26), P(x + 8 + flick, c.Tuft == Tuft.Shaggy ? 19 : 16) }
            };
            using (var ball = new Silhouette(c, rig))
            {
                ball.Stroke(8, rig.Tail);
                ball.Oval(x - 18, 30, 36, 32);
                ball.Draw(g, c.Fur, Edge(c));
            }
            if (c.Pattern == Pattern.Solid)
            {
                Crease(g, c, P(x - 13, 47), P(x - 6, 52), P(x - 5, 60));
                Crease(g, c, P(x + 13, 47), P(x + 6, 52), P(x + 5, 60));
            }
            g.Restore(state);
        }

        // On its back with its paws in the air. The head is to the left, so the far hind leg is its left one.
        static void BellyUp(Graphics g, float k, double t, Coat c)
        {
            float x = Mix(33, 30, k), kick = (float)Math.Sin(t * 15);
            var rig = new Rig
            {
                Chest = P(x + 13, 48), Trunk = new RectangleF(x - 6, 39, 40, 23),
                Tail = new[] { P(x + 28, 55), P(x + 39, 59), P(x + 45, 52 + kick * 3) }
            };
            var state = g.Save();
            // Drawn a little smaller, so big ears and long hair stay on the canvas.
            g.TranslateTransform(42, 58);
            g.ScaleTransform(0.86f, 0.86f);
            g.TranslateTransform(-42, -60);
            Reach(g, c, P(x + 17, 47), P(x + 17 + kick * 2, 33), false, true);
            if (c.NoLeftBackFoot)
                using (var stump = new Silhouette(c, new Rig()))
                {
                    stump.Stroke(10, P(x + 27, 46), P(x + 30, 39));
                    if (pass == 2) stump.Outline(g, Edge(c), 1.4f);
                    stump.Draw(g, c.Fur, Color.Transparent);
                }
            else Reach(g, c, P(x + 27, 47), P(x + 32 - kick * 2, 35), false, true);
            using (var body = new Silhouette(c, rig))
            {
                body.Stroke(7.5f, rig.Tail);
                body.Oval(x - 6, 39, 40, 23);
                body.Draw(g, c.Fur, Edge(c));
            }
            if (pass == 2) Smudge(g, Color.FromArgb(c.Pattern == Pattern.Solid ? 170 : 90, c.Belly), P(x + 16, 48), 15, 10);
            LooseHead(g, c, P(x - 9, 43), -105 + kick * 5, true);
            PointF front = P(x + 9 - kick * 2, 37), hind = P(x + 28 + kick * 2, 41);
            Reach(g, c, P(x + 11, 49), front, false);
            Reach(g, c, P(x + 25, 52), hind, false, true);
            Beans(g, PawAt(x + 11, 49, front.X, front.Y));
            Beans(g, PawAt(x + 25, 52, hind.X, hind.Y));
            g.Restore(state);
        }

        // Up again with its back to us, glancing round over its shoulder and then away.
        static void TurnedAway(Graphics g, double t, Coat c)
        {
            float k = (float)Math.Min(1, (t - 1.65) / 0.18), flick = Wag(c, t, 6, 3);
            var rig = new Rig
            {
                Profile = true, Back = true, Trunk = new RectangleF(24, 28, 33, 34),
                Paws = new[] { c.NoLeftBackFoot ? Away : P(32, 58), P(53, 58) },
                Tail = new[] { P(52, 56), P(65, 57), P(69, 47), P(63 + flick, 41) }
            };
            using (var body = new Silhouette(c, rig))
            {
                body.Stroke(8.5f, rig.Tail);
                body.Oval(26, 39, 33, 23);
                body.Stroke(25, P(45, 49), P(37, Mix(48, 41, k)), P(33, Mix(44, 33, k)));
                foreach (var paw in rig.Paws) body.Oval(paw.X - 7, paw.Y - 4.5f, 14, 9);
                body.Draw(g, c.Fur, Edge(c));
            }
            Crease(g, c, P(49, 44), P(52, 51), P(49, 59));
            float sink = c.Tuft == Tuft.Shaggy ? 4 : 0;
            foreach (var paw in rig.Paws)
                for (int side = -1; pass == 2 && side <= 1; side += 2)
                    Streak(g, Color.FromArgb(150, Line), 0.7f, P(paw.X - 7, paw.Y + side * 1.8), P(paw.X - 3.5, paw.Y + side * 1.8));
            if (t < 2.25) LooseHead(g, c, P(Mix(33, 28, k), Mix(39, 28, k) + sink), -14 * k, false, false, c.Dog);
            else LooseHead(g, c, P(30, 27 + sink), -6, false, true);
        }

        static void Zzz(Graphics g, double t, bool left)
        {
            for (int i = 0; i < 3; i++)
            {
                double k = (t * 0.45 + i / 3.0) % 1.0;
                float x = (float)(left ? 24 - k * 16 : 58 + k * 16);
                float y = (float)(30 - k * 28);
                using (var f = new Font("Arial", 6f + (float)k * 5f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var path = new GraphicsPath())
                {
                    path.AddString("z", f.FontFamily, (int)f.Style, f.Size * 1.4f, new PointF(x, y), StringFormat.GenericDefault);
                    int alpha = (int)(255 * (1 - k));
                    using (var p = new Pen(Color.FromArgb(alpha, 255, 255, 255), 2.4f)) g.DrawPath(p, path);
                    using (var b = new SolidBrush(Color.FromArgb(alpha, 60, 90, 180))) g.FillPath(b, path);
                }
            }
        }

        static void Bubble(Graphics g, bool left, string word)
        {
            float x = left ? 0.5f : 50.5f;
            g.FillEllipse(Brushes.White, x, 0, 29, 13);
            using (var p = new Pen(Line, 1f)) g.DrawEllipse(p, x, 0, 29, 13);
            using (var f = new Font("Arial", 7f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var b = new SolidBrush(Line))
                g.DrawString(word, f, b, x + 3.5f, 2.5f);
        }

        // The dog's pointer: a bone, clicking with the end at the top left.
        public static Bitmap Bone(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(size / 32f, size / 32f);
                var knobs = new[] { P(5.3, 9.8), P(9.8, 5.3), P(22.2, 26.7), P(26.7, 22.2) };
                // White halo, then the dark edge, then the bone itself, each a little smaller.
                Color[] colors = { Color.White, Color.FromArgb(255, 120, 90, 60), Color.FromArgb(255, 252, 240, 214) };
                float[] radius = { 5.3f, 4.5f, 3.2f }, width = { 10.6f, 8.8f, 6.2f };
                for (int i = 0; i < colors.Length; i++)
                {
                    foreach (var knob in knobs) Spot(g, colors[i], knob, radius[i], radius[i]);
                    using (var p = new Pen(colors[i], width[i])) g.DrawLine(p, 8, 8, 24, 24);
                }
            }
            return bmp;
        }

        // The mouse pointer: a catnip sprig whose leaf tip, at the top left, is the click point.
        public static Bitmap Catnip(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(size / 32f, size / 32f);
                var leafGreen = Color.FromArgb(255, 110, 190, 80);
                var darkGreen = Color.FromArgb(255, 35, 100, 45);
                var vein = Color.FromArgb(255, 205, 240, 160);

                // Big serrated leaf along the diagonal from the tip (2, 2) to the stem (21, 21).
                const int teeth = 6;
                var one = new List<PointF>();
                var other = new List<PointF>();
                for (int i = 1; i < teeth; i++)
                {
                    double u = (double)i / teeth;
                    double half = 9.5 * Math.Sin(Math.PI * Math.Pow(u, 1.3));
                    double along = 2 + 19 * u;
                    double outer = (half + 0.7) * 0.7071, inner = (half - 0.9) * 0.7071;
                    one.Add(P(along + outer + 0.7, along - outer + 0.7));
                    one.Add(P(along + inner + 0.9, along - inner + 0.9));
                    other.Add(P(along - outer + 0.7, along + outer + 0.7));
                    other.Add(P(along - inner + 0.9, along + inner + 0.9));
                }
                var outline = new List<PointF> { P(2, 2) };
                outline.AddRange(one);
                outline.Add(P(22, 22));
                other.Reverse();
                outline.AddRange(other);

                using (var leaf = new GraphicsPath())
                {
                    leaf.AddPolygon(outline.ToArray());
                    // White halo first so the pointer also shows on dark backgrounds.
                    using (var p = new Pen(Color.White, 3.2f)) { p.LineJoin = LineJoin.Round; g.DrawPath(p, leaf); g.DrawLine(p, 21, 21, 28, 29); }
                    using (var p = new Pen(darkGreen, 2.4f)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, 21, 21, 28, 29); }
                    using (var b = new SolidBrush(leafGreen)) g.FillPath(b, leaf);
                    using (var p = new Pen(darkGreen, 1.3f)) { p.LineJoin = LineJoin.Round; g.DrawPath(p, leaf); }
                }
                using (var p = new Pen(vein, 1.1f))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    g.DrawLine(p, 5, 5, 20, 20);
                    for (int i = 9; i <= 17; i += 4)
                    {
                        g.DrawLine(p, i, i, i + 3.5f, i - 0.5f);
                        g.DrawLine(p, i, i, i - 0.5f, i + 3.5f);
                    }
                }
                // A few purple blossoms on the stem.
                foreach (var f in new[] { P(24, 19.5), P(27.5, 22), P(25, 23.5) })
                    using (var b = new SolidBrush(Color.FromArgb(255, 165, 110, 215)))
                    using (var p = new Pen(Color.White, 0.8f))
                    {
                        g.FillEllipse(b, f.X - 2.3f, f.Y - 2.3f, 4.6f, 4.6f);
                        g.DrawEllipse(p, f.X - 2.3f, f.Y - 2.3f, 4.6f, 4.6f);
                    }
            }
            return bmp;
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
        [StructLayout(LayoutKind.Sequential)] public struct ICONINFO { public bool fIcon; public int xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int processId);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dst, ref POINT pos, ref SIZE size, IntPtr src, ref POINT srcPos, int key, ref BLEND blend, int flags);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool GetIconInfo(IntPtr icon, out ICONINFO info);
        [DllImport("user32.dll")] public static extern IntPtr CreateIconIndirect(ref ICONINFO info);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll")] public static extern bool SetSystemCursor(IntPtr cursor, uint id);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint action, uint param, IntPtr pv, uint winIni);

        public delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref POINT point);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int max);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

        // Full screen means the picture inside the window fills the whole monitor, taskbar included.
        // Some games (Dota 2 among them) say they have a title bar while showing none, so the
        // inside area is measured. A maximized window with a title bar never counts.
        public static bool Covers(Rectangle window, Rectangle inside, Rectangle screen, int style, string className)
        {
            if (className == "Progman" || className == "WorkerW") return false; // The desktop itself.
            bool titled = (style & 0x00C00000) == 0x00C00000, maximized = (style & 0x01000000) != 0;
            if (!titled) return window.Contains(screen);
            return !maximized && inside.Contains(screen);
        }

        // True while a game, video or slideshow has the whole screen.
        public static bool FullScreenInFront()
        {
            int state;
            // 3: exclusive full-screen game. 4: presentation mode.
            if (SHQueryUserNotificationState(out state) == 0 && (state == 3 || state == 4)) return true;
            IntPtr front = GetForegroundWindow();
            RECT r;
            if (front == IntPtr.Zero || !GetWindowRect(front, out r)) return false;
            var name = new System.Text.StringBuilder(64);
            GetClassName(front, name, name.Capacity);
            RECT c;
            var corner = new POINT(0, 0);
            if (!GetClientRect(front, out c) || !ClientToScreen(front, ref corner)) return false;
            return Covers(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), new Rectangle(corner.X, corner.Y, c.Right, c.Bottom),
                          Screen.FromHandle(front).Bounds, GetWindowLong(front, -16), name.ToString());
        }

        // Only asks whether a typing key is down or was just tapped. Nothing is recorded.
        public static bool TypingKeyDown()
        {
            bool typed = false;
            for (int key = 0x08; key <= 0xDF; key++)
            {
                bool types = key == 0x08 || key == 0x09 || key == 0x0D || key == 0x20 || key == 0x2E
                    || (key >= 0x30 && key <= 0x5A) || (key >= 0x60 && key <= 0x6F) || (key >= 0xBA && key <= 0xC0) || key >= 0xDB;
                // Every key is read each time, so an old tap is not noticed late.
                if (types && (GetAsyncKeyState(key) & 0x8001) != 0) typed = true;
            }
            return typed;
        }

        public static void RestoreCursors() { SystemParametersInfo(0x0057 /* SPI_SETCURSORS */, 0, IntPtr.Zero, 0); }

        public static void SetPointer(bool dog)
        {
            // Only the arrow and link hand are replaced; text and resize cursors stay normal.
            foreach (uint id in new uint[] { 32512, 32649, 32650 })
            {
                using (var bmp = dog ? CatArt.Bone(32) : CatArt.Catnip(32))
                {
                    IntPtr icon = bmp.GetHicon();
                    ICONINFO info;
                    if (GetIconInfo(icon, out info))
                    {
                        info.fIcon = false; info.xHotspot = info.yHotspot = dog ? 4 : 2;
                        IntPtr cursor = CreateIconIndirect(ref info);
                        if (cursor != IntPtr.Zero) SetSystemCursor(cursor, id); // Windows takes ownership.
                        DeleteObject(info.hbmMask); DeleteObject(info.hbmColor);
                    }
                    DestroyIcon(icon);
                }
            }
        }
    }

    class Settings
    {
        public int Coat = 0; public float Size = 1.5f; public bool Sound = false, Catnip = true, Border = true, HideFullScreen = true, FadeTyping = true;

        public static readonly string[] SizeNames = { "Small", "Medium", "Large", "Huge" };
        public static readonly float[] SizeValues = { 1f, 1.5f, 2f, 3f };

        public Coat Pet { get { return ChonkingCursorApp.Coat.All[Coat]; } }
        public bool Dog { get { return Pet.Dog; } }

        // Names the user has given their pets. Kept under each pet's own name, so pets added later cannot shift them.
        public const int NameLength = 20;
        readonly Dictionary<string, string> names = new Dictionary<string, string>();

        public bool Renamed(int coat) { return names.ContainsKey(ChonkingCursorApp.Coat.All[coat].Name); }

        public string NameOf(int coat)
        {
            string own = ChonkingCursorApp.Coat.All[coat].Name, given;
            return names.TryGetValue(own, out given) ? given : own;
        }

        // An empty name gives the pet its own name back.
        public void Rename(int coat, string name)
        {
            string own = ChonkingCursorApp.Coat.All[coat].Name;
            name = (name ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (name.Length > NameLength) name = name.Substring(0, char.IsHighSurrogate(name[NameLength - 1]) ? NameLength - 1 : NameLength).Trim();
            if (name.Length == 0 || name == own) names.Remove(own);
            else names[own] = name;
        }

        static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ChonkingCursor", "settings.txt"); }
        }

        static string NamesPath { get { return Path.Combine(Path.GetDirectoryName(FilePath), "names.txt"); } }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                foreach (var line in File.ReadAllLines(NamesPath))
                {
                    var parts = line.Split('\t');
                    if (parts.Length == 2 && parts[1].Trim().Length > 0) s.names[parts[0]] = parts[1];
                }
            }
            catch (IOException) { }
            try
            {
                var v = File.ReadAllText(FilePath).Split('|');
                s.Coat = Math.Max(0, Math.Min(ChonkingCursorApp.Coat.All.Length - 1, int.Parse(v[0])));
                s.Size = Math.Max(1f, Math.Min(3f, float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture)));
                s.Sound = bool.Parse(v[2]);
                s.Catnip = bool.Parse(v[3]);
                if (v.Length > 4) s.Border = bool.Parse(v[4]);
                if (v.Length > 5) s.HideFullScreen = bool.Parse(v[5]);
                if (v.Length > 6) s.FadeTyping = bool.Parse(v[6]);
            }
            catch (IOException) { }
            catch (FormatException) { }
            catch (IndexOutOfRangeException) { }
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, string.Join("|", new[] {
                Coat.ToString(), Size.ToString(System.Globalization.CultureInfo.InvariantCulture), Sound.ToString(), Catnip.ToString(), Border.ToString(), HideFullScreen.ToString(), FadeTyping.ToString() }));
            var lines = new List<string>();
            foreach (var pair in names) lines.Add(pair.Key + "\t" + pair.Value);
            File.WriteAllLines(NamesPath, lines.ToArray());
        }
    }

    // Synthesizes a meow and a bark so no audio files are needed.
    static class Voice
    {
        const int Rate = 22050;
        static readonly SoundPlayer Meow = Player(MeowSamples());
        // Recordings of real dogs (the sounds folder), built into the exe. Loaded when first wanted.
        static readonly Dictionary<string, SoundPlayer> Barks = new Dictionary<string, SoundPlayer>();

        static SoundPlayer Of(Coat coat)
        {
            if (!coat.Dog) return Meow;
            SoundPlayer bark;
            if (!Barks.TryGetValue(coat.Sound, out bark))
                Barks[coat.Sound] = bark = new SoundPlayer(Assembly.GetExecutingAssembly().GetManifestResourceStream(coat.Sound + ".wav"));
            return bark;
        }

        static SoundPlayer Player(short[] samples)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write("RIFF".ToCharArray()); w.Write(36 + samples.Length * 2); w.Write("WAVEfmt ".ToCharArray());
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2);
            w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(samples.Length * 2);
            foreach (short sample in samples) w.Write(sample);
            ms.Position = 0;
            return new SoundPlayer(ms);
        }

        static short[] MeowSamples()
        {
            var samples = new short[(int)(Rate * 0.55)];
            double phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                double k = (double)i / samples.Length;
                double freq = 520 + 330 * Math.Sin(Math.PI * Math.Min(1, k * 1.3)) - 140 * k;
                phase += 2 * Math.PI * freq / Rate;
                double env = Math.Min(1, k * 9) * Math.Pow(1 - k, 1.3);
                double tone = Math.Sin(phase) + 0.55 * Math.Sin(2 * phase) * (1 - k) + 0.3 * Math.Sin(3 * phase) * Math.Sin(Math.PI * k);
                samples[i] = (short)(tone / 1.85 * env * 9000);
            }
            return samples;
        }

        public static void Play(Coat coat)
        {
            var player = Of(coat);
            player.Stream.Position = 0;
            player.Play();
        }
    }

    // Gets the newest release from GitHub and puts it where this exe is. Only ever runs when asked.
    static class Updater
    {
        const string Releases = "https://github.com/kimallencastillo/chonking-cursor/releases/latest";
        public static bool Restart; // Set once the new exe is in place; the program starts it on the way out.

        public static Version Current { get { return Short(Assembly.GetExecutingAssembly().GetName().Version); } }

        static Version Short(Version v) { return new Version(v.Major, v.Minor, v.Build); }

        // GitHub answers with a redirect to the newest release, whose address ends in its tag.
        public static async Task<Version> Latest()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2, which GitHub insists on.
            var request = (HttpWebRequest)WebRequest.Create(Releases);
            request.AllowAutoRedirect = false;
            request.UserAgent = "ChonkingCursor";
            using (var response = await request.GetResponseAsync())
            {
                var tag = Regex.Match(response.Headers["Location"] ?? "", @"/tag/v?(\d+\.\d+\.\d+)$");
                if (!tag.Success) throw new InvalidDataException("No release was found.");
                return new Version(tag.Groups[1].Value);
            }
        }

        // The download is checked before it replaces anything. A running exe cannot be overwritten, but it can be renamed.
        public static async Task Install(string exe)
        {
            string fresh = exe + ".new", old = exe + ".old";
            using (var web = new WebClient())
            {
                web.Headers[HttpRequestHeader.UserAgent] = "ChonkingCursor";
                await web.DownloadFileTaskAsync(Releases + "/download/ChonkingCursor.exe", fresh);
            }
            var found = AssemblyName.GetAssemblyName(fresh); // Fails unless it is a whole .NET program.
            if (found.Name != "ChonkingCursor" || Short(found.Version) <= Current)
                throw new InvalidDataException("The download is not a newer Chonking Cursor.");
            File.Delete(old);
            File.Move(exe, old);
            try { File.Move(fresh, exe); }
            catch { File.Move(old, exe); throw; }
        }
    }

    // A flat rounded button to match the manager window, filled in when it is the chosen one.
    class Chip : Button
    {
        public bool Chosen;
        public Color Under = ManagerForm.Paper; // What shows around the rounded corners.
        protected bool Hover;

        public Chip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Invalidate(); base.OnMouseLeave(e); }

        // The rounded background and, for keyboard users, the focus ring.
        protected void Back(Graphics g, Color fill, Color rim, float rimWidth, float corner)
        {
            g.Clear(Under);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = ManagerForm.Rounded(new RectangleF(rimWidth / 2, rimWidth / 2, Width - rimWidth - 1, Height - rimWidth - 1), corner))
            using (var b = new SolidBrush(fill))
            using (var p = new Pen(rim, rimWidth))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            if (Focused && ShowFocusCues)
                using (var path = ManagerForm.Rounded(new RectangleF(4, 4, Width - 9, Height - 9), corner * 0.7f))
                using (var p = new Pen(ManagerForm.Ink) { DashStyle = DashStyle.Dot })
                    g.DrawPath(p, path);
        }

        protected void Caption(Graphics g, Color color, RectangleF area)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (var b = new SolidBrush(color))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(Text, Font, b, area, format);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var fill = Chosen ? ManagerForm.Orange : Hover && Enabled ? ManagerForm.Warm : Color.White;
            Back(e.Graphics, fill, Chosen ? ManagerForm.Orange : ManagerForm.Rim, 1.5f, Height * 0.3f);
            Caption(e.Graphics, !Enabled ? Color.Silver : Chosen ? Color.White : ManagerForm.Ink, new RectangleF(0, 0, Width, Height));
        }
    }

    // A picture of one cat or dog, with its name underneath.
    class ThemeCard : Chip
    {
        public int Index; // Position in Coat.All.

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var fill = Chosen ? ManagerForm.Warm : Hover ? Color.FromArgb(226, 235, 243) : ManagerForm.Sky;
            Back(g, fill, Chosen ? ManagerForm.Orange : fill, 3, Width * 0.14f);
            float k = Width / 104f;
            // The sitting cat is a little right of the middle of its canvas.
            using (var cat = CatArt.Render(Pose.Sit, 0.8, Coat.All[Index], 1.1f * k, false))
                g.DrawImage(cat, -6 * k, 5 * k, cat.Width, cat.Height);
            Caption(g, ManagerForm.Ink, new RectangleF(0, Height - 26 * k, Width, 22 * k));
        }
    }

    class Stage : Panel
    {
        public Stage() { DoubleBuffered = true; }
    }

    // The window for choosing a cat or dog and changing the settings.
    class ManagerForm : Form
    {
        public static readonly Color Paper = Color.FromArgb(255, 248, 239), Sky = Color.FromArgb(236, 241, 247), Orange = Color.FromArgb(242, 154, 56),
                                     Warm = Color.FromArgb(255, 233, 205), Ink = Color.FromArgb(58, 42, 34), Rim = Color.FromArgb(226, 210, 192);

        readonly Settings settings;
        readonly Func<bool> paused;
        readonly Action changed;
        readonly float k; // Display scaling.
        readonly Stage stage = new Stage();
        readonly List<ThemeCard> cards = new List<ThemeCard>();
        readonly List<Chip> sizes = new List<Chip>();
        readonly List<KeyValuePair<CheckBox, Func<bool>>> options = new List<KeyValuePair<CheckBox, Func<bool>>>();
        readonly Chip meowButton, rollButton, pauseButton, catsTab, dogsTab;
        readonly CheckBox pointerOption;
        readonly TextBox nameBox;
        int renaming = -1;       // The pet whose name is being typed.
        bool dogs;               // Which pictures are showing.
        int synced = -1;         // The pet last shown as chosen.
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 50 };
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        readonly Font nameFont = new Font("Segoe UI", 12f, FontStyle.Bold);

        public static GraphicsPath Rounded(RectangleF r, float corner)
        {
            var path = new GraphicsPath();
            float d = corner * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public ManagerForm(Settings settings, Func<bool> paused, Action changed, Action meow, Action roll, Action pause, Action quit, Action update)
        {
            this.settings = settings;
            this.paused = paused;
            this.changed = changed;
            using (var g = CreateGraphics()) k = g.DpiX / 96f;

            Text = "Chonking Cursor";
            BackColor = Paper;
            ForeColor = Ink;
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(S(796), S(490));
            StartPosition = FormStartPosition.CenterScreen;

            stage.Bounds = Box(16, 16, 260, 206);
            stage.Paint += PaintStage;
            Controls.Add(stage);

            // The pet's name is changed right where it is shown.
            var renameButton = new Chip { Text = "Rename", Bounds = Box(180, 8, 72, 24), Under = Sky };
            renameButton.Click += delegate { BeginRename(); };
            stage.Controls.Add(renameButton);
            nameBox = new TextBox { Visible = false, MaxLength = Settings.NameLength, TextAlign = HorizontalAlignment.Center, BorderStyle = BorderStyle.FixedSingle, Font = nameFont, ForeColor = Ink, Bounds = Box(30, 172, 200, 28) };
            nameBox.KeyDown += (sender, e) =>
            {
                if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Escape) return;
                e.SuppressKeyPress = true; // No beep.
                EndRename(e.KeyCode == Keys.Enter);
            };
            nameBox.Leave += delegate { EndRename(true); };
            stage.Controls.Add(nameBox);
            stage.MouseMove += (sender, e) => stage.Cursor = e.Y >= stage.Height - 34 * k ? Cursors.IBeam : Cursors.Default;
            stage.MouseClick += (sender, e) => { if (e.Y >= stage.Height - 34 * k) BeginRename(); else EndRename(true); };
            MouseClick += delegate { EndRename(true); };

            Heading("Size", 296, 14);
            for (int i = 0; i < Settings.SizeNames.Length; i++)
            {
                float value = Settings.SizeValues[i];
                var chip = Button(Settings.SizeNames[i], 296 + i * 123, 40);
                chip.Click += delegate { settings.Size = value; changed(); };
                sizes.Add(chip);
            }

            Heading("Options", 296, 82);
            Option("Sounds", 296, 108, () => settings.Sound, () => { settings.Sound = !settings.Sound; if (settings.Sound) Voice.Play(settings.Pet); });
            pointerOption = Option("Catnip pointer", 296, 132, () => settings.Catnip, () => settings.Catnip = !settings.Catnip);
            Option("White border", 296, 156, () => settings.Border, () => settings.Border = !settings.Border);
            Option("Hide during full screen", 540, 108, () => settings.HideFullScreen, () => settings.HideFullScreen = !settings.HideFullScreen);
            Option("See-through while typing", 540, 132, () => settings.FadeTyping, () => settings.FadeTyping = !settings.FadeTyping);

            meowButton = Button("Meow", 296, 188);
            meowButton.Click += delegate { meow(); };
            rollButton = Button("Roll", 419, 188);
            rollButton.Click += delegate { roll(); };
            pauseButton = Button("Pause", 542, 188);
            pauseButton.Click += delegate { pause(); };
            var quitButton = Button("Quit", 665, 188);
            quitButton.Click += delegate { quit(); };

            Heading("Theme", 16, 234);
            catsTab = Tab("Cats", 84, false);
            dogsTab = Tab("Dogs", 164, true);
            var updateButton = new Chip { Text = "Check for updates", Bounds = Box(640, 232, 140, 26) };
            updateButton.Click += delegate { update(); };
            Controls.Add(updateButton);
            foreach (var names in new[] { Coat.Menu, Coat.DogMenu })
                for (int i = 0; i < names.Length; i++)
                {
                    string name = names[i];
                    var card = new ThemeCard { Text = name, Index = Array.FindIndex(Coat.All, coat => coat.Name == name), Bounds = Box(16 + i % 7 * 110, 264 + i / 7 * 108, 104, 102), Font = new Font("Segoe UI", 8f) };
                    card.Click += delegate { settings.Coat = card.Index; clock.Restart(); changed(); };
                    cards.Add(card);
                    Controls.Add(card);
                }

            timer.Tick += delegate { if (WindowState != FormWindowState.Minimized) stage.Invalidate(); };
            timer.Start();
            Sync();
        }

        int S(float value) { return (int)Math.Round(value * k); }

        Rectangle Box(float x, float y, float w, float h) { return new Rectangle(S(x), S(y), S(w), S(h)); }

        void Heading(string text, int x, int y)
        {
            Controls.Add(new Label { Text = text, Location = new Point(S(x), S(y)), AutoSize = true, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) });
        }

        Chip Button(string text, int x, int y)
        {
            var chip = new Chip { Text = text, Bounds = Box(x, y, 115, 34) };
            Controls.Add(chip);
            return chip;
        }

        // Shows the cats or the dogs; picking a picture is what changes the pet.
        Chip Tab(string text, int x, bool showDogs)
        {
            var chip = new Chip { Text = text, Bounds = Box(x, 232, 74, 26) };
            chip.Click += delegate { dogs = showDogs; Sync(); };
            Controls.Add(chip);
            return chip;
        }

        // A tick box that always shows the saved setting, wherever it was changed from.
        CheckBox Option(string text, int x, int y, Func<bool> value, Action toggle)
        {
            var box = new CheckBox { Text = text, Location = new Point(S(x), S(y)), AutoSize = true, AutoCheck = false, Cursor = Cursors.Hand };
            box.Click += delegate { toggle(); changed(); };
            options.Add(new KeyValuePair<CheckBox, Func<bool>>(box, value));
            Controls.Add(box);
            return box;
        }

        public void BeginRename()
        {
            if (renaming < 0)
            {
                renaming = settings.Coat;
                nameBox.Text = settings.NameOf(renaming);
                nameBox.Visible = true;
            }
            nameBox.Focus();
            nameBox.SelectAll();
        }

        void EndRename(bool keep)
        {
            if (renaming < 0) return;
            int coat = renaming;
            renaming = -1;
            string name = nameBox.Text;
            nameBox.Visible = false;
            if (keep) { settings.Rename(coat, name); changed(); }
        }

        // Brings the window up to date with the settings.
        public void Sync()
        {
            // Another pet was picked from the tray menu while a name was being typed.
            if (renaming >= 0 && renaming != settings.Coat) EndRename(true);
            if (synced != settings.Coat) { synced = settings.Coat; dogs = settings.Dog; }
            foreach (var card in cards) { card.Visible = Coat.All[card.Index].Dog == dogs; card.Chosen = card.Index == settings.Coat; card.Text = settings.NameOf(card.Index); card.Invalidate(); }
            catsTab.Chosen = !dogs; catsTab.Invalidate();
            dogsTab.Chosen = dogs; dogsTab.Invalidate();
            int rows = ((dogs ? Coat.DogMenu : Coat.Menu).Length + 6) / 7;
            ClientSize = new Size(S(796), S(274 + rows * 108));
            meowButton.Text = settings.Dog ? "Bark" : "Meow"; meowButton.Invalidate();
            pointerOption.Text = settings.Dog ? "Bone pointer" : "Catnip pointer";
            for (int i = 0; i < sizes.Count; i++) { sizes[i].Chosen = Math.Abs(settings.Size - Settings.SizeValues[i]) < 0.01; sizes[i].Invalidate(); }
            foreach (var option in options) option.Key.Checked = option.Value();
            bool stopped = paused();
            meowButton.Enabled = rollButton.Enabled = !stopped;
            pauseButton.Text = stopped ? "Resume" : "Pause";
            pauseButton.Chosen = stopped;
            pauseButton.Invalidate();
            stage.Invalidate();
        }

        // The chosen pet going through a few of its movements.
        void PaintStage(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Rounded(new RectangleF(0, 0, stage.Width - 1, stage.Height - 1), 16 * k))
            using (var b = new SolidBrush(Sky))
                g.FillPath(b, path);

            var poses = new[] { Pose.Sit, Pose.Walk, Pose.Stand, Pose.Run, Pose.Roll, Pose.Sleep };
            var seconds = new[] { 3.5, 3.0, 1.5, 2.5, CatArt.RollSeconds, 3.5 };
            double t = clock.Elapsed.TotalSeconds % 16.6;
            int i = 0;
            while (i < poses.Length - 1 && t >= seconds[i]) t -= seconds[i++];
            if (poses[i] == Pose.Walk) t = t * 8 / 11;
            if (poses[i] == Pose.Run) t = t * 17 / 11;
            var coat = Coat.All[settings.Coat];
            using (var cat = CatArt.Render(poses[i], t, coat, 2.4f * k, false))
                g.DrawImage(cat, (stage.Width - cat.Width) / 2f - (poses[i] == Pose.Sit ? 14 * k : 0), 4 * k, cat.Width, cat.Height);

            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var b = new SolidBrush(Ink))
            using (var format = new StringFormat { Alignment = StringAlignment.Center })
                g.DrawString(settings.NameOf(settings.Coat), nameFont, b, new RectangleF(0, stage.Height - 32 * k, stage.Width, 28 * k), format);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            EndRename(true);
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Dispose();
            base.OnFormClosed(e);
        }
    }

    class CatForm : Form
    {
        readonly Settings settings = Settings.Load();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

        PointF cat;              // Position of the cat's feet, in screen pixels.
        Point lastMouse, previousMouse;
        readonly Gait gait = new Gait();
        readonly Spin spin = new Spin();
        double stride;           // Where the legs are in their cycle.
        Pose pose = Pose.Sit;
        double poseStart, lastActivity, lastTick, nextTopmost;
        bool faceLeft, wasDown, paused, away; // away: hidden while something is full screen.
        double nextScreenCheck;
        bool typing;             // See-through while typing, until the mouse moves again.
        Point typingMouse;
        ManagerForm manager;
        bool checking;           // For an update.
        double rollUntil;        // Scrolling keeps her rolling until then.

        // What the pet gets up to before falling asleep, and for how long.
        static readonly Pose[] Acts = { Pose.Lick, Pose.Scratch, Pose.Play, Pose.Knock, Pose.Stretch };
        static readonly double[] ActSeconds = { 3.5, 2.6, 4.5, 4.2, 2.4 };
        readonly Random random = new Random();
        int act, acts;           // The last one played, and how many since the pet last moved.

        public CatForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            lastMouse = previousMouse = Cursor.Position;
            cat = new PointF(lastMouse.X - 60, lastMouse.Y + 60);

            tray.Visible = true;
            tray.DoubleClick += delegate { OpenManager(); };
            BuildMenu();
            UpdateLook();

            new Thread(WatchWheel) { IsBackground = true }.Start();

            timer.Interval = 30;
            timer.Tick += delegate { Step(); };
            timer.Start();
        }

        // The wheel cannot be polled like the buttons, so Windows reports each turn of it here.
        // It has a thread of its own because Windows silently drops a listener that is slow to answer.
        void WatchWheel()
        {
            Native.HookProc listener = (code, wParam, lParam) =>
            {
                int message = (int)wParam;
                if (code >= 0 && (message == 0x020A || message == 0x020E)) rollUntil = Now + 0.9;
                return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
            };
            Native.SetWindowsHookEx(14 /* WH_MOUSE_LL */, listener, Native.GetModuleHandle(null), 0);
            Application.Run();
            GC.KeepAlive(listener);
        }

        // Layered, click-through, never focused, hidden from Alt+Tab.
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x20 | 0x08000000 | 0x80 | 0x8;
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        void BuildMenu()
        {
            tray.Text = settings.Renamed(settings.Coat) ? settings.NameOf(settings.Coat) : "Chonking Cursor";
            var menu = new ContextMenuStrip();
            var rename = new ToolStripMenuItem("Rename pet...");
            rename.Click += delegate { OpenManager(); manager.BeginInvoke((Action)manager.BeginRename); };
            var cats = Themes("Cat theme", Coat.Menu);
            var dogs = Themes("Dog theme", Coat.DogMenu);
            var sizes = new ToolStripMenuItem("Size");
            for (int i = 0; i < Settings.SizeNames.Length; i++)
            {
                float value = Settings.SizeValues[i];
                var item = new ToolStripMenuItem(Settings.SizeNames[i]) { Checked = Math.Abs(settings.Size - value) < 0.01 };
                item.Click += delegate { settings.Size = value; Changed(); };
                sizes.DropDownItems.Add(item);
            }
            var sound = new ToolStripMenuItem("Sounds") { Checked = settings.Sound };
            sound.Click += delegate { settings.Sound = !settings.Sound; Changed(); if (settings.Sound) Voice.Play(settings.Pet); };
            var catnip = new ToolStripMenuItem(settings.Dog ? "Bone pointer" : "Catnip pointer") { Checked = settings.Catnip };
            catnip.Click += delegate { settings.Catnip = !settings.Catnip; Changed(); };
            var border = new ToolStripMenuItem("White border") { Checked = settings.Border };
            border.Click += delegate { settings.Border = !settings.Border; Changed(); };
            var hide = new ToolStripMenuItem("Hide during full screen") { Checked = settings.HideFullScreen };
            hide.Click += delegate { settings.HideFullScreen = !settings.HideFullScreen; Changed(); };
            var quiet = new ToolStripMenuItem("See-through while typing") { Checked = settings.FadeTyping };
            quiet.Click += delegate { settings.FadeTyping = !settings.FadeTyping; Changed(); };
            var pause = new ToolStripMenuItem("Pause") { Checked = paused };
            pause.Click += delegate { TogglePause(); };
            var meow = new ToolStripMenuItem(settings.Dog ? "Bark" : "Meow");
            meow.Click += delegate { DoMeow(); };
            var roll = new ToolStripMenuItem("Roll");
            roll.Click += delegate { DoRoll(); };
            var quit = new ToolStripMenuItem("Quit");
            quit.Click += delegate { Close(); };

            var update = new ToolStripMenuItem("Check for updates");
            update.Click += delegate { CheckForUpdate(); };

            var open = new ToolStripMenuItem("Open manager");
            open.Click += delegate { OpenManager(); };

            menu.Items.AddRange(new ToolStripItem[] { open, rename, new ToolStripSeparator(), cats, dogs, sizes, sound, catnip, border, hide, quiet, new ToolStripSeparator(), meow, roll, pause, update, quit });
            var old = tray.ContextMenuStrip;
            tray.ContextMenuStrip = menu;
            if (old != null) BeginInvoke((Action)old.Dispose);
        }

        ToolStripMenuItem Themes(string title, string[] names)
        {
            var menu = new ToolStripMenuItem(title);
            foreach (var name in names)
            {
                int index = Array.FindIndex(Coat.All, coat => coat.Name == name);
                // A single & in a menu would underline the next letter.
                string label = settings.Renamed(index) ? settings.NameOf(index) + " (" + name + ")" : name;
                var item = new ToolStripMenuItem(label.Replace("&", "&&")) { Checked = settings.Coat == index };
                item.Click += delegate { settings.Coat = index; Changed(); };
                menu.DropDownItems.Add(item);
            }
            return menu;
        }

        void Changed() { settings.Save(); BuildMenu(); UpdateLook(); SyncManager(); }

        void DoMeow() { lastActivity = Now; SetPose(Pose.Meow); if (settings.Sound) Voice.Play(settings.Pet); }

        void DoRoll() { lastActivity = Now; SetPose(Pose.Roll); }

        void SyncManager() { if (manager != null && !manager.IsDisposed) manager.Sync(); }

        public void OpenManager()
        {
            if (manager == null || manager.IsDisposed)
            {
                manager = new ManagerForm(settings, () => paused, Changed, DoMeow, DoRoll, TogglePause, Close, CheckForUpdate);
                manager.Icon = (Icon)tray.Icon.Clone(); // The tray's own icon is replaced on each change.
                manager.Show();
            }
            else if (manager.WindowState == FormWindowState.Minimized) manager.WindowState = FormWindowState.Normal;
            manager.Activate();
        }

        // Asks GitHub for a newer release and installs it if the user agrees.
        async void CheckForUpdate()
        {
            if (checking) return;
            checking = true;
            OpenManager(); // Something for the messages to sit on.
            try
            {
                var latest = await Updater.Latest();
                if (latest <= Updater.Current) Say("You have the latest version, " + Updater.Current + ".", MessageBoxButtons.OK);
                else if (Say("Version " + latest + " is ready. Update now? Chonking Cursor will restart.", MessageBoxButtons.YesNo) == DialogResult.Yes)
                {
                    await Updater.Install(Application.ExecutablePath);
                    Updater.Restart = true;
                    Close();
                }
            }
            catch (Exception e) { Say("Could not update: " + e.Message, MessageBoxButtons.OK); }
            checking = false;
        }

        DialogResult Say(string text, MessageBoxButtons buttons)
        {
            IWin32Window over = manager != null && !manager.IsDisposed ? manager : null;
            return MessageBox.Show(over, text, "Chonking Cursor", buttons);
        }

        void TogglePause()
        {
            paused = !paused;
            if (paused) { Hide(); timer.Stop(); }
            else { away = typing = false; nextScreenCheck = 0; Show(); lastActivity = Now; lastTick = Now; timer.Start(); }
            BuildMenu(); UpdateLook(); SyncManager();
        }

        void UpdateLook()
        {
            CatArt.Sticker = settings.Border;
            Native.RestoreCursors();
            if (settings.Catnip && !paused && !away) Native.SetPointer(settings.Dog);

            using (var bmp = settings.Dog ? CatArt.Bone(32) : CatArt.Catnip(32))
            {
                var old = tray.Icon;
                IntPtr h = bmp.GetHicon();
                using (var temp = Icon.FromHandle(h)) tray.Icon = (Icon)temp.Clone();
                Native.DestroyIcon(h);
                if (old != null) old.Dispose();
            }
        }

        double Now { get { return clock.Elapsed.TotalSeconds; } }

        void SetPose(Pose p) { pose = p; poseStart = Now; }

        // Step aside, with the normal pointer back, while something is full screen.
        void SetAway(bool value)
        {
            if (value == away) return;
            away = value;
            if (away) Hide();
            else { Show(); lastActivity = Now; wasDown = true; }
            UpdateLook();
        }

        void Step()
        {
            double now = Now, dt = Math.Min(0.1, now - lastTick);
            lastTick = now;
            float scale = settings.Size * DeviceScale;

            if (now >= nextScreenCheck)
            {
                nextScreenCheck = now + 0.5;
                SetAway(settings.HideFullScreen && Native.FullScreenInFront());
            }
            if (away) { lastMouse = previousMouse = Cursor.Position; return; }

            // Typing: let the text show through until the mouse is moved on purpose.
            if (settings.FadeTyping && Native.TypingKeyDown())
            {
                typingMouse = Cursor.Position;
                typing = true;
            }
            else if (typing)
            {
                Point at = Cursor.Position;
                if (!settings.FadeTyping || Math.Abs(at.X - typingMouse.X) + Math.Abs(at.Y - typingMouse.Y) > 25 * DeviceScale)
                {
                    typing = false;
                    lastActivity = now;
                }
            }

            Point mouse = Cursor.Position;
            bool moved = Math.Abs(mouse.X - lastMouse.X) + Math.Abs(mouse.Y - lastMouse.Y) > 2;
            if (moved) lastMouse = mouse;
            bool down = (Native.GetAsyncKeyState(1) & 0x8000) != 0 || (Native.GetAsyncKeyState(2) & 0x8000) != 0;
            bool clicked = down && !wasDown;
            wasDown = down;
            if (moved || clicked) lastActivity = now;

            // Stand beside the pointer, feet level with it, so a paw can reach it.
            float side = mouse.X >= cat.X ? -1 : 1;
            var target = new PointF(mouse.X + side * 30 * scale, mouse.Y + 4 * scale);
            float dx = target.X - cat.X, dy = target.Y - cat.Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            double age = now - poseStart, idle = now - lastActivity;

            double k = DeviceScale;
            double mdx = mouse.X - previousMouse.X, mdy = mouse.Y - previousMouse.Y;
            previousMouse = mouse;
            gait.Update(dt, Math.Sqrt(mdx * mdx + mdy * mdy), dist, k);
            bool moving = pose == Pose.Walk || pose == Pose.Run;

            bool tapping = pose == Pose.Pounce;
            bool circled = spin.Update(dt, mdx, mdy, k);

            // Circling the mouse makes her dizzy, and she stays down until it passes.
            if (pose == Pose.Dizzy) { if (age > 3.2) { gait.Running = false; SetPose(Pose.Stand); } }
            else if (circled) { SetPose(Pose.Dizzy); if (settings.Sound) Voice.Play(settings.Pet); }
            else if (clicked)
            {
                faceLeft = mouse.X < cat.X;
                SetPose(Pose.Pounce);
            }
            else if (tapping && age < 0.35)
            {
                // Leap so the paw really lands on the pointer.
                if (age < 0.13)
                {
                    float share = (float)Math.Min(1, dt / Math.Max(dt, 0.13 - age));
                    cat.X += dx * share;
                    cat.Y += dy * share;
                }
            }
            // A roll plays to the end, and starts over for as long as the wheel turns.
            else if (pose == Pose.Roll && age < CatArt.RollSeconds) { }
            else if (now < rollUntil) SetPose(Pose.Roll);
            // Once under way, keep going while the mouse does, so slow movement does not stutter.
            else if (dist > 8 * scale || (moving && (dist > 3 * k || idle < 0.25)))
            {
                if (pose == Pose.Sleep && settings.Sound) Voice.Play(settings.Pet);
                acts = 0;
                Pose wanted = gait.Running ? Pose.Run : Pose.Walk;
                if (pose != wanted) SetPose(wanted);
                double speed = gait.Speed(dist, k, settings.Size);
                if (dist > 0.5f)
                {
                    float move = Math.Min(dist, (float)(speed * dt));
                    cat.X += dx / dist * move;
                    cat.Y += dy / dist * move;
                }
                if (Math.Abs(dx) > 4) faceLeft = dx < 0;
                stride += dt * (gait.Running ? 17 : Math.Max(6, Math.Min(13, 5 + speed / k / 60)));
            }
            else if (moving) { faceLeft = mouse.X < cat.X; gait.Running = false; SetPose(Pose.Stand); }
            // Resting: stand, sit, get drowsy, sleep.
            else if (tapping) { if (age > 0.9) SetPose(Pose.Stand); }
            else if (pose == Pose.Meow) { if (age > 1.0) SetPose(Pose.Sit); }
            else if (pose == Pose.Roll) { SetPose(Pose.Sit); poseStart -= 0.35; }
            else if (pose == Pose.Stand && age > 1.6) SetPose(Pose.Sit);
            else if (Array.IndexOf(Acts, pose) >= 0)
            {
                // Already sitting afterwards, so the tail stays down.
                if (age > ActSeconds[Array.IndexOf(Acts, pose)]) { SetPose(Pose.Sit); poseStart -= 0.35; }
            }
            else if (pose == Pose.Sit && age > 2.6 && acts < 3)
            {
                act = (act + 1 + random.Next(2)) % Acts.Length; // Steps of one or two, so three in a row all differ.
                acts++;
                SetPose(Acts[act]);
            }
            else if (pose == Pose.Sit && age > 2.6) SetPose(Pose.Lie);
            else if (pose == Pose.Lie && age > 1.0) SetPose(Pose.Sleep);

            double time = pose == Pose.Walk || pose == Pose.Run ? stride / 11 : now - poseStart;
            using (var bmp = CatArt.Render(pose, time, Coat.All[settings.Coat], scale, faceLeft))
                Present(bmp, (int)(cat.X - bmp.Width / 2f), (int)(cat.Y - bmp.Height * 60f / CatArt.H));

            if (now > nextTopmost)
            {
                nextTopmost = now + 1;
                Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            }
        }

        float deviceScale;
        float DeviceScale
        {
            get
            {
                if (deviceScale == 0) using (var g = CreateGraphics()) deviceScale = g.DpiX / 96f;
                return deviceScale;
            }
        }

        void Present(Bitmap bmp, int x, int y)
        {
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            IntPtr mem = Native.CreateCompatibleDC(screen);
            IntPtr hbmp = bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr old = Native.SelectObject(mem, hbmp);
            var pos = new Native.POINT(x, y);
            var size = new Native.SIZE(bmp.Width, bmp.Height);
            var src = new Native.POINT(0, 0);
            var blend = new Native.BLEND { Op = 0, Flags = 0, Alpha = (byte)(typing ? 75 : 255), Format = 1 }; // 75 of 255: about 30% solid.
            Native.UpdateLayeredWindow(Handle, screen, ref pos, ref size, mem, ref src, 0, ref blend, 2);
            Native.SelectObject(mem, old);
            Native.DeleteObject(hbmp);
            Native.DeleteDC(mem);
            Native.ReleaseDC(IntPtr.Zero, screen);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            if (manager != null && !manager.IsDisposed) manager.Close();
            tray.Visible = false;
            tray.Dispose();
            Native.RestoreCursors();
            base.OnFormClosed(e);
        }
    }

    static class Program
    {
        // Renders every pose to one PNG, for checking the art.
        static void Sheet(string path)
        {
            const float s = 3f;
            var poses = (Pose[])Enum.GetValues(typeof(Pose));
            using (var sheet = new Bitmap((int)(CatArt.W * s) * poses.Length, (int)(CatArt.H * s) * Coat.All.Length))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(255, 205, 220, 230));
                for (int c = 0; c < Coat.All.Length; c++)
                    for (int p = 0; p < poses.Length; p++)
                        using (var bmp = CatArt.Render(poses[p], poses[p] == Pose.Lie ? 0.5 : 0.6, Coat.All[c], s, c % 2 == 1))
                            g.DrawImage(bmp, p * bmp.Width, c * bmp.Height, bmp.Width, bmp.Height);
                sheet.Save(path, ImageFormat.Png);
            }
        }

        // Renders every movement at 20 frames per second, for making review GIFs.
        static void Frames(string folder)
        {
            var poses = new[] { Pose.Stand, Pose.Sit, Pose.Lie, Pose.Sleep, Pose.Walk, Pose.Run, Pose.Pounce, Pose.Dizzy, Pose.Roll, Pose.Meow,
                                Pose.Lick, Pose.Scratch, Pose.Play, Pose.Knock, Pose.Stretch };
            var seconds = new[] { 1.6, 2.6, 1.4, 4.4, 4.4, 2.6, 0.9, 3.2, CatArt.RollSeconds, 1.2, 3.5, 2.6, 4.5, 4.2, 2.4 };
            Directory.CreateDirectory(folder);
            using (var pointer = CatArt.Catnip(84))
                for (int m = 0; m < poses.Length; m++)
                    for (int i = 0; i < (int)Math.Round(seconds[m] * 20); i++)
                    {
                        double t = i / 20.0;
                        // Walking and running are timed by the stride, at a typical pace for each.
                        if (poses[m] == Pose.Walk) t = t * 8 / 11;
                        if (poses[m] == Pose.Run) t = t * 17 / 11;
                        using (var cat = CatArt.Render(poses[m], t, Coat.All[0], 4f, false))
                        using (var frame = new Bitmap(cat.Width + 24, cat.Height + 12))
                        using (var g = Graphics.FromImage(frame))
                        {
                            g.Clear(Color.FromArgb(255, 236, 236, 236));
                            g.DrawImage(cat, 0, 0, cat.Width, cat.Height);
                            if (poses[m] == Pose.Pounce) g.DrawImage(pointer, (70 + CatArt.Pad) * 4, 56 * 4, 40, 40);
                            frame.Save(Path.Combine(folder, string.Format("{0:00}-{1}-{2:000}.png", m + 1, poses[m], i)), ImageFormat.Png);
                        }
                    }
        }

        const string InstanceName = "ChonkingCursorSingleInstance", QuitName = "ChonkingCursorQuit";

        // Closes the running copy, as setup and uninstall need, and waits until it has gone.
        static void AskToQuit()
        {
            try { using (var running = EventWaitHandle.OpenExisting(QuitName)) running.Set(); }
            catch (WaitHandleCannotBeOpenedException) { return; }
            for (int i = 0; i < 100; i++)
            {
                try { using (Mutex.OpenExisting(InstanceName)) { } }
                catch (WaitHandleCannotBeOpenedException) { break; }
                Thread.Sleep(50);
            }
            Thread.Sleep(500); // The process takes a moment more to let go of its file.
        }

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--sheet") { Sheet(args[1]); return; }
            if (args.Length == 2 && args[0] == "--walk")
            {
                using (var strip = new Bitmap(CatArt.W * 4 * 4, CatArt.H * 4 * 2))
                using (var g = Graphics.FromImage(strip))
                {
                    g.Clear(Color.FromArgb(255, 236, 236, 236));
                    for (int i = 0; i < 4; i++)
                        for (int row = 0; row < 2; row++) // Walk on top, run below.
                            using (var bmp = CatArt.Render(row == 0 ? Pose.Walk : Pose.Run, i * Math.PI / 2 / 11, Coat.All[0], 4f, false))
                                g.DrawImage(bmp, i * bmp.Width, row * bmp.Height, bmp.Width, bmp.Height);
                    strip.Save(args[1], ImageFormat.Png);
                }
                return;
            }
            if (args.Length == 2 && args[0] == "--actions")
            {
                var poses = new[] { Pose.Stand, Pose.Sit, Pose.Sit, Pose.Lie, Pose.Lie, Pose.Sleep,
                                    Pose.Pounce, Pose.Pounce, Pose.Walk, Pose.Dizzy };
                var times = new[] { 0.5, 0.1, 1.0, 0.25, 0.9, 1.6, 0.04, 0.2, 0.3, 0.6 };
                using (var strip = new Bitmap(CatArt.W * 4 * 5, CatArt.H * 4 * 2))
                using (var g = Graphics.FromImage(strip))
                using (var pointer = CatArt.Catnip(84))
                {
                    g.Clear(Color.FromArgb(255, 236, 236, 236));
                    for (int i = 0; i < poses.Length; i++)
                        using (var bmp = CatArt.Render(poses[i], times[i], Coat.All[0], 4f, false))
                        {
                            int x = i % 5 * bmp.Width, y = i / 5 * bmp.Height;
                            g.DrawImage(bmp, x, y, bmp.Width, bmp.Height);
                            if (i == 6 || i == 7) g.DrawImage(pointer, x + (70 + CatArt.Pad) * 4, y + 56 * 4, 40, 40); // Where the pointer sits.
                        }
                    strip.Save(args[1], ImageFormat.Png);
                }
                return;
            }
            if (args.Length == 2 && args[0] == "--frames") { Frames(args[1]); return; }
            if (args.Length == 4 && args[0] == "--pose")
            {
                var pose = (Pose)Enum.Parse(typeof(Pose), args[1]);
                using (var bmp = CatArt.Render(pose, 0.8, Coat.All[int.Parse(args[2])], 6f, pose != Pose.Sit))
                    bmp.Save(args[3], ImageFormat.Png);
                return;
            }
            if (args.Length == 2 && args[0] == "--screen")
            {
                Native.SetProcessDPIAware();
                var screen = new Rectangle(0, 0, 1920, 1080);
                const int titled = 0x00C00000, maximized = 0x01000000;
                var above = Rectangle.FromLTRB(-8, -8, 1928, 1040);  // A maximized window with the taskbar showing.
                var whole = Rectangle.FromLTRB(-8, -8, 1928, 1088);  // The same with no taskbar.
                File.WriteAllLines(args[1], new[] {
                    "borderless game     hides " + Native.Covers(screen, screen, screen, 0, "Game"),
                    "game with title bit hides " + Native.Covers(screen, screen, screen, titled, "SDL_app"),
                    "maximized window    hides " + Native.Covers(above, Rectangle.FromLTRB(0, 23, 1920, 1032), screen, titled | maximized, "App"),
                    "maximized, no bar   hides " + Native.Covers(whole, Rectangle.FromLTRB(0, 23, 1920, 1080), screen, titled | maximized, "App"),
                    "maximized, own bar  hides " + Native.Covers(whole, screen, screen, titled | maximized, "App"),
                    "normal big window   hides " + Native.Covers(whole, Rectangle.FromLTRB(0, 23, 1920, 1080), screen, titled, "App"),
                    "small popup         hides " + Native.Covers(new Rectangle(100, 100, 400, 300), new Rectangle(100, 100, 400, 300), screen, 0, "Popup"),
                    "desktop             hides " + Native.Covers(screen, screen, screen, 0, "WorkerW"),
                    "in front right now  hides " + Native.FullScreenInFront() });
                return;
            }
            if (args.Length == 2 && args[0] == "--spin")
            {
                var names = new[] { "slow circles", "fast circles", "straight line", "zigzag", "one circle", "figure of eight", "still" };
                var log = new List<string>();
                for (int m = 0; m < names.Length; m++)
                {
                    var spin = new Spin();
                    int hits = 0; double px = 0, py = 0;
                    int ticks = m == 4 ? 33 : 100; // Three seconds, or exactly one lap.
                    for (int i = 0; i <= ticks; i++)
                    {
                        double s = i * 0.03, x = 0, y = 0;
                        if (m == 0 || m == 4) { x = 150 * Math.Cos(s * 2 * Math.PI); y = 150 * Math.Sin(s * 2 * Math.PI); }
                        if (m == 1) { x = 120 * Math.Cos(s * 6 * Math.PI); y = 120 * Math.Sin(s * 6 * Math.PI); }
                        if (m == 2) x = s * 600;
                        if (m == 3) { x = Math.Abs(s * 3 % 2 - 1) * 400; y = s * 40; }
                        if (m == 5) { x = 200 * Math.Sin(s * 4); y = 100 * Math.Sin(s * 8); }
                        if (i > 0 && spin.Update(0.03, x - px, y - py, 1)) hits++;
                        px = x; py = y;
                    }
                    log.Add(string.Format("{0,-16} dizzy {1} time(s)", names[m], hits));
                }
                File.WriteAllLines(args[1], log.ToArray());
                return;
            }
            if (args.Length == 2 && args[0] == "--gait")
            {
                var gait = new Gait();
                var log = new List<string>();
                double target = 0, at = 0;
                // Mouse speed in pixels per second, held for one second each.
                foreach (double mouseSpeed in new double[] { 80, 300, 1500, 2500, 200, 0 })
                {
                    int runs = 0; double lag = 0;
                    for (int i = 0; i < 33; i++)
                    {
                        target += mouseSpeed * 0.03;
                        double dist = target - at;
                        gait.Update(0.03, mouseSpeed * 0.03, dist, 1);
                        at += Math.Min(dist, gait.Speed(dist, 1, 1.5) * 0.03);
                        if (gait.Running) runs++;
                        lag = target - at;
                    }
                    log.Add(string.Format("mouse {0,4} px/s: running {1,2} of 33 frames, cat {2:0} px behind", mouseSpeed, runs, lag));
                }
                File.WriteAllLines(args[1], log.ToArray());
                return;
            }
            if (args.Length == 2 && args[0] == "--pointer")
            {
                using (var big = CatArt.Catnip(256)) big.Save(args[1], ImageFormat.Png);
                return;
            }
            if (args.Length == 2 && args[0] == "--manager")
            {
                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Action nothing = delegate { };
                var settings = Settings.Load();
                CatArt.Sticker = settings.Border;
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
                        picture.Save(args[1], ImageFormat.Png);
                    }
                }
                return;
            }
            if (args.Length == 1 && args[0] == "--restore") { Native.RestoreCursors(); return; }
            if (args.Length == 1 && args[0] == "--quit") { AskToQuit(); return; }

            bool first;
            using (var mutex = new Mutex(true, InstanceName, out first))
            {
                const string showName = "ChonkingCursorShowManager";
                if (!first)
                {
                    try
                    {
                        Native.AllowSetForegroundWindow(-1);
                        using (var running = EventWaitHandle.OpenExisting(showName)) running.Set();
                    }
                    catch (WaitHandleCannotBeOpenedException) { } // An older version is running.
                    return;
                }
                // Left over from an update. If the old copy has not quite gone, it is removed next time.
                try { File.Delete(Application.ExecutablePath + ".old"); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                AppDomain.CurrentDomain.UnhandledException += delegate { Native.RestoreCursors(); };
                Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e)
                {
                    Native.RestoreCursors();
                    MessageBox.Show(e.Exception.Message, "Chonking Cursor");
                    Environment.Exit(1);
                };
                SystemEvents.SessionEnding += delegate { Native.RestoreCursors(); };

                var form = new CatForm();
                var show = new EventWaitHandle(false, EventResetMode.AutoReset, showName);
                ThreadPool.RegisterWaitForSingleObject(show, delegate
                {
                    if (form.IsHandleCreated) form.BeginInvoke((Action)form.OpenManager);
                }, null, -1, false);
                var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitName);
                ThreadPool.RegisterWaitForSingleObject(quit, delegate
                {
                    if (form.IsHandleCreated) form.BeginInvoke((Action)form.Close);
                }, null, -1, false);
                int seconds;
                if (args.Length == 2 && args[0] == "--seconds" && int.TryParse(args[1], out seconds))
                {
                    var stop = new System.Windows.Forms.Timer { Interval = seconds * 1000 };
                    stop.Tick += delegate { form.Close(); };
                    stop.Start();
                }
                Application.Run(form);
                Native.RestoreCursors();
            }
            // Only now, with the single-instance lock let go, or the new copy would just hand over to this one.
            if (Updater.Restart) System.Diagnostics.Process.Start(Application.ExecutablePath);
        }
    }
}
