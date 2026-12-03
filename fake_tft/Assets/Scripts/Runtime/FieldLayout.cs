using System;

namespace TftPrototype.Runtime
{
    // Drawing and hit testing share this reference canvas and pointy-top hex geometry.
    public struct FieldPoint
    {
        public double X, Y;
        public FieldPoint(double x, double y) { X = x; Y = y; }
    }
    public struct FieldRect
    {
        public double X, Y, Width, Height;
        public FieldRect(double x, double y, double width, double height)
        { X = x; Y = y; Width = width; Height = height; }
        public bool Contains(FieldPoint p)
        { return p.X >= X && p.X < X + Width && p.Y >= Y && p.Y < Y + Height; }
        public FieldPoint Center { get { return new FieldPoint(X + Width / 2, Y + Height / 2); } }
    }
    public static class FieldLayout
    {
        public const double Width = 1600, Height = 1000, Radius = 52;
        public static readonly double HexWidth = Math.Sqrt(3) * Radius;
        public static readonly FieldRect SellArea = new FieldRect(1270, 778, 278, 74);
        public static FieldPoint TileCenter(int tile)
        {
            int row = tile / 7, col = tile % 7;
            return new FieldPoint(800 - 3.25 * HexWidth + (col + (row % 2) * .5) * HexWidth,
                154 + row * Radius * 1.5);
        }
        public static FieldRect Bench(int slot) { return new FieldRect(417 + slot * 86, 778, 78, 74); }
        public static FieldRect ItemSlot(int slot) {return new FieldRect(40+(slot%5)*48,506+(slot/5)*48,42,42);}
        public static int ItemAt(FieldPoint point)
        {
            for(int slot=0;slot<25;slot++)if(ItemSlot(slot).Contains(point))return slot;
            return -1;
        }
        public static bool ContainsHex(FieldPoint point, FieldPoint center, double radius)
        {
            double x = Math.Abs(point.X - center.X), y = Math.Abs(point.Y - center.Y);
            return x <= Math.Sqrt(3) * radius / 2 && y <= radius - x / Math.Sqrt(3);
        }
        public static int TileAt(FieldPoint point)
        {
            for (int tile = 0; tile < 56; tile++)
                if (ContainsHex(point, TileCenter(tile), Radius)) return tile;
            return -1;
        }
        public static int BenchAt(FieldPoint point)
        {
            for (int slot = 0; slot < 9; slot++) if (Bench(slot).Contains(point)) return slot;
            return -1;
        }
        public static FieldPoint FromScreen(double x, double y, double screenWidth, double screenHeight)
        {
            double scale = Math.Min(screenWidth / Width, screenHeight / Height);
            return new FieldPoint((x - (screenWidth - Width * scale) / 2) / scale,
                (y - (screenHeight - Height * scale) / 2) / scale);
        }
    }
}
