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

    public void Map(GameEngine game)
    {
        int tile = game.TileSize;
        Rect(MapX - 2, MapY - 2, game.Columns * tile + 4, game.Rows * tile + 4, Border);
        Rect(MapX, MapY, game.Columns * tile, game.Rows * tile, new Color(12, 19, 24));
        for (int row = 0; row < game.Rows; row++)
        for (int col = 0; col < game.Columns; col++)
        {
            char cell = game.Map[row, col];
            float x = MapX + col * tile, y = MapY + row * tile;
            if (cell == '#')
            {
                Rect(x + 1, y + 1, tile - 2, tile - 2, new Color(150, 83, 53));
                for (int band = 0; band < 4; band++)
                {
                    Rect(x + 1, y + band * 8 + 6, tile - 2, 2, new Color(70, 47, 37));
                    Rect(x + (band % 2 == 0 ? 16 : 8), y + band * 8, 2, 8, new Color(70, 47, 37));
                }
            }
            else if (cell == 'S')
            {
                Rect(x + 1, y + 1, tile - 2, tile - 2, new Color(98, 116, 128));
                Rect(x + 4, y + 4, tile - 9, tile - 9, new Color(143, 159, 164));
                Rect(x + 7, y + 7, 3, 3, White); Rect(x + 22, y + 22, 3, 3, Border);
            }
            else if (cell == '~')
            {
                Rect(x, y, tile, tile, new Color(28, 71, 101));
                for (int band = 0; band < 3; band++) Rect(x + 3 + band % 2 * 7, y + 5 + band * 10, 19, 2, new Color(60, 124, 154));
            }
            else if (cell == 'B')
            {
                Rect(x + 2, y + 2, tile - 4, tile - 4, game.BaseAlive ? new Color(187, 160, 98) : new Color(80, 61, 57));
                if (game.BaseAlive)
                {
                    Rect(x + 7, y + 9, 18, 8, new Color(45, 43, 39));
                    Rect(x + 12, y + 6, 8, 19, new Color(45, 43, 39));
                    Rect(x + 4, y + 6, 5, 4, Gold); Rect(x + 23, y + 6, 5, 4, Gold);
                }
                if (game.ShieldRemaining > 0) Outline(x, y, tile, tile, Green);
            }
        }
        foreach (Bonus bonus in game.Bonuses)
        {
            float x = MapX + bonus.X - 12, y = MapY + bonus.Y - 12;
            Color color = bonus.Kind == BonusKind.Life ? Green : bonus.Kind == BonusKind.Freeze ? Blue : Gold;
            Rect(x, y, 24, 24, color);
            Label(bonus.Kind == BonusKind.Life ? "+" : bonus.Kind == BonusKind.Freeze ? "T" : "S", x + 5, y - 1, 20, new Color(15, 25, 30));
        }
        foreach (Tank tank in game.Tanks)
        {
            Color color = tank.IsPlayer ? PlayerColors[GamePlayerColor(tank.PlayerIndex)] : tank.Armored ? Red : new Color(181, 188, 188);
            TankIcon(MapX + tank.X, MapY + tank.Y, tank.Facing, color, game.TankSize, tank.Armored && tank.Health > 1);
            if (tank.Invulnerable > 0) Outline(MapX + tank.X - 15, MapY + tank.Y - 15, 30, 30, Blue);
        }
        foreach (Bullet bullet in game.Bullets) Rect(MapX + bullet.X - 3, MapY + bullet.Y - 3, 6, 6, bullet.Owner >= 0 ? Gold : Red);
        // Листва рисуется последней и частично прячет танки, но не влияет на движение.
        for (int row = 0; row < game.Rows; row++)
        for (int col = 0; col < game.Columns; col++)
            if (game.Map[row, col] == 'G')
            {
                float x = MapX + col * tile, y = MapY + row * tile;
                Rect(x + 2, y + 2, 13, 11, new Color(45, 104, 62, 190));
                Rect(x + 13, y + 13, 16, 16, new Color(55, 126, 66, 190));
                Rect(x + 1, y + 20, 8, 9, new Color(75, 148, 77, 190));
            }
    }

    public Func<int, int> GamePlayerColor { get; set; } = i => i;

    private void Outline(float x, float y, float width, float height, Color color)
    {
        Rect(x, y, width, 2, color); Rect(x, y + height - 2, width, 2, color);
        Rect(x, y, 2, height, color); Rect(x + width - 2, y, 2, height, color);
    }

    public void Dispose() { rectangle.Dispose(); text.Dispose(); font.Dispose(); }
}
