using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Distortion.Quest
{
    // Only the current alpha mask is saved. Undo/redo stays in memory for this play session.
    public sealed class ChalkDrawing
    {
        public const int Width = 1060, Height = 840;
        private const int HistoryLimit = 24;
        private const string Format = "chalk1:";
        private readonly List<byte[]> undo = new(), redo = new();
        private byte[] pixels = new byte[Width * Height];
        private bool pending, erase, connected;
        private int lastX, lastY;
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;
        public bool Dirty { get; private set; }
        private int first = Width * Height, last = -1;
        public bool HasChanges => last >= first;
        public bool Blank => Array.FindIndex(pixels, v => v != 0) < 0;

        public void UpdateRange(out int start, out int end, bool full)
        {
            start = full ? 0 : first;
            end = full ? pixels.Length - 1 : last;
            first = pixels.Length;
            last = -1;
        }

        private void Invalidate()
        {
            first = 0;
            last = pixels.Length - 1;
            Dirty = true;
        }
        public byte this[int index] => pixels[index];

        public ChalkDrawing(string saved = null)
        {
            if (string.IsNullOrEmpty(saved) || !saved.StartsWith(Format, StringComparison.Ordinal)
                || saved.Length > 1500000) return;
            try
            {
                using var input = new MemoryStream(Convert.FromBase64String(saved.Substring(Format.Length)));
                using var stream = new DeflateStream(input, CompressionMode.Decompress);
                int pos = 0;
                while (pos < pixels.Length)
                {
                    int count = stream.Read(pixels, pos, pixels.Length - pos);
                    if (count == 0) break;
                    pos += count;
                }
                if (pos != pixels.Length || stream.ReadByte() != -1)
                    Array.Clear(pixels, 0, pixels.Length);
            }
            catch (Exception e) when (e is FormatException || e is InvalidDataException || e is IOException)
            {
                Array.Clear(pixels, 0, pixels.Length);
            }
        }

        public string Encode()
        {
            using var output = new MemoryStream();
            using (var stream = new DeflateStream(output, CompressionLevel.Fastest, true))
                stream.Write(pixels, 0, pixels.Length);
            Dirty = false;
            return Format + Convert.ToBase64String(output.ToArray());
        }

        private void Remember()
        {
            byte[] snapshot;
            if (undo.Count == HistoryLimit)
            {
                snapshot = undo[0];
                undo.RemoveAt(0);
            }
            else snapshot = redo.Count > 0 ? redo[0] : new byte[pixels.Length];
            Buffer.BlockCopy(pixels, 0, snapshot, 0, pixels.Length);
            undo.Add(snapshot);
            redo.Clear();
        }

        public void Begin(int x, int y, bool erasing)
        {
            connected = false;
            pending = true;
            erase = erasing;
            Move(x, y);
        }

        // Leaving the surface breaks the line so re-entry doesn't draw across the notes.
        public void BreakLine() => connected = false;

        public void Move(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) { BreakLine(); return; }
            if (!connected) { lastX = x; lastY = y; }
            int dx = x - lastX, dy = y - lastY;
            int steps = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)) / (erase ? 5 : 1));
            for (int i = 1; i <= steps; i++)
                Dot(lastX + dx * i / steps, lastY + dy * i / steps);
            connected = true;
            lastX = x; lastY = y;
        }

        private void Dot(int x, int y)
        {
            int radius = erase ? 23 : 3;
            for (int v = Math.Max(0, y - radius); v <= Math.Min(Height - 1, y + radius); v++)
            for (int u = Math.Max(0, x - radius); u <= Math.Min(Width - 1, x + radius); u++)
            {
                int d = (u - x) * (u - x) + (v - y) * (v - y);
                if (d > radius * radius) continue;
                int k = v * Width + u;
                byte value = erase ? (byte)0 : d > 6 ? (byte)96 : (byte)255;
                if (erase ? pixels[k] == 0 : pixels[k] >= value) continue;
                if (pending) { Remember(); pending = false; }
                pixels[k] = value;
                Dirty = true;
                first = Math.Min(first, k);
                last = Math.Max(last, k);
            }
        }

        public void Clear()
        {
            if (Blank) return;
            Remember();
            Array.Clear(pixels, 0, pixels.Length);
            Invalidate();
        }

        public void Undo() => Restore(undo, redo);
        public void Redo() => Restore(redo, undo);

        private void Restore(List<byte[]> from, List<byte[]> to)
        {
            if (from.Count == 0) return;
            to.Add(pixels);
            pixels = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            Invalidate();
        }
    }
}
