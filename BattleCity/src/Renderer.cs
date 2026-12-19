using SFML.Graphics;
using SFML.System;

namespace BattleCity;

// Простые геометрические фигуры вместо спрайтов: все изображения видны прямо в коде.
public sealed class Renderer : IDisposable
{
    public static readonly Color Gold = new(245, 194, 80);
    public static readonly Color White = new(231, 235, 232);
    public static readonly Color Muted = new(148, 161, 165);
    public static readonly Color Red = new(238, 104, 91);
    public static readonly Color Green = new(111, 209, 148);
    public static readonly Color Blue = new(104, 194, 233);
    public static readonly Color PanelColor = new(27, 38, 45);
    public static readonly Color Selection = new(49, 61, 60);
    public static readonly Color Border = new(57, 74, 80);
    public static readonly Color[] PlayerColors = [Gold, Blue, Green, new(224, 135, 186), White];
    private readonly RenderWindow window;
    private readonly Font font;
    private readonly RectangleShape rectangle = new();
    private readonly Text text;
    private const float MapX = 32, MapY = 86;

    public Renderer(RenderWindow window, string fontPath)
    {
        this.window = window;
        font = new Font(fontPath);
        text = new Text("", font);
    }

    public void Begin()
    {
        window.Clear(new Color(17, 25, 31));
        for (int y = 0; y < 830; y += 32) Line(0, y, 1000, y, new Color(21, 30, 36));
    }

    public void Rect(float x, float y, float width, float height, Color color)
    {
        rectangle.Position = new Vector2f(x, y);
        rectangle.Size = new Vector2f(width, height);
        rectangle.FillColor = color;
        rectangle.OutlineThickness = 0;
        window.Draw(rectangle);
    }

    public void Line(float x1, float y1, float x2, float y2, Color color)
    {
        if (Math.Abs(y2 - y1) < 0.1f) Rect(x1, y1, x2 - x1, 1, color);
        else if (Math.Abs(x2 - x1) < 0.1f) Rect(x1, y1, 1, y2 - y1, color);
    }

    public void Label(string value, float x, float y, uint size, Color color)
    {
        text.DisplayedString = value;
        text.CharacterSize = size;
        text.FillColor = color;
        text.Position = new Vector2f(x, y);
        window.Draw(text);
    }

    public void Center(string value, float y, uint size, Color color)
    {
        text.DisplayedString = value;
        text.CharacterSize = size;
        float width = text.GetLocalBounds().Width;
        Label(value, 500 - width / 2, y, size, color);
    }

    public void FitLabel(string value, float x, float y, float maxWidth, uint size, Color color)
    {
        text.DisplayedString = value;
        text.CharacterSize = size;
        while (text.GetLocalBounds().Width > maxWidth && size > 9) text.CharacterSize = --size;
        Label(value, x, y, size, color);
    }

    public void Panel(float x, float y, float width, float height)
    {
        Rect(x - 1, y - 1, width + 2, height + 2, Border);
        Rect(x, y, width, height, PanelColor);
    }

    public void Overlay() => Rect(0, 0, 1000, 830, new Color(7, 13, 18, 218));

    public void Button(string value, float x, float y, float width, bool active)
    {
        Rect(x, y, width, 54, active ? Selection : PanelColor);
        if (active) Rect(x, y, 3, 54, Gold);
        text.DisplayedString = value;
        text.CharacterSize = 19;
        Label(value, x + (width - text.GetLocalBounds().Width) / 2, y + 14, 19, active ? Gold : White);
    }

    public void MenuButton(string value, int index, int selected, float y, float width)
    {
        float x = (1000 - width) / 2 + 30;
        bool active = index == selected;
        Button(value, x, y, width - 60, active);
        if (active) TankIcon(x - 34, y + 27, Direction.Right, Gold, 24, false);
    }

    public void BackgroundTanks()
    {
        TankIcon(110, 390, Direction.Up, new Color(37, 48, 48), 106, true);
        TankIcon(890, 490, Direction.Down, new Color(37, 48, 48), 106, false);
        Line(60, 76, 940, 76, Border);
        Line(60, 777, 940, 777, Border);
    }

    public void Flag(float x, float y)
    {
        Rect(x, y, 3, 32, White);
        Rect(x + 3, y, 24, 15, Gold);
        Rect(x - 4, y + 30, 13, 3, White);
    }

    public void TankIcon(float x, float y, Direction direction, Color color, float size, bool armored)
    {
        // Рисуем детали танка в локальных координатах, затем поворачиваем на 90 градусов.
        void Part(float localX, float localY, float w, float h, Color fill)
        {
            float a = localX, b = localY;
            float width = w, height = h;
            switch (direction)
            {
                case Direction.Right: a = -localY - h; b = localX; width = h; height = w; break;
                case Direction.Down: a = -localX - w; b = -localY - h; break;
                case Direction.Left: a = localY; b = -localX - w; width = h; height = w; break;
            }
            Rect(x + a * size, y + b * size, width * size, height * size, fill);
        }
        Color dark = new((byte)(color.R * 0.43f), (byte)(color.G * 0.43f), (byte)(color.B * 0.43f));
        Part(-0.5f, -0.48f, 0.22f, 0.96f, dark);
        Part(0.28f, -0.48f, 0.22f, 0.96f, dark);
        for (int i = 0; i < 4; i++)
        {
            Part(-0.48f, -0.4f + i * 0.22f, 0.18f, 0.1f, color);
            Part(0.30f, -0.4f + i * 0.22f, 0.18f, 0.1f, color);
        }
        Part(-0.26f, -0.35f, 0.52f, 0.75f, color);
        Part(-0.18f, -0.22f, 0.36f, 0.40f, dark);
        Part(-0.07f, -0.66f, 0.14f, 0.62f, color);
        if (armored) Part(-0.16f, 0.23f, 0.32f, 0.10f, White);
    }


    public Func<int, int> GamePlayerColor { get; set; } = i => i;

    private void Outline(float x, float y, float width, float height, Color color)
    {
        Rect(x, y, width, 2, color); Rect(x, y + height - 2, width, 2, color);
        Rect(x, y, 2, height, color); Rect(x + width - 2, y, 2, height, color);
    }

    public void Dispose() { rectangle.Dispose(); text.Dispose(); font.Dispose(); }
}
