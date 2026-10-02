using SFML.Graphics;
using SFML.System;
using SFML.Window;

namespace BattleCity;

public enum Screen { Menu, About, Settings, ExitConfirm, Preview }

// Интерфейс этого снимка содержит только возможности уже выполненных шагов.
public sealed class GameApp : IDisposable
{
    private readonly RenderWindow window;
    private readonly Renderer draw;
    private readonly GameConfig config;
    private readonly UserSettings settings;
    private readonly string? screenshots;
    private Screen screen = Screen.Menu, returnScreen = Screen.Menu;
    private int selected, smokeFrame;
    private readonly string[] menu = ["1 PLAYER", "2 PLAYERS", "О СОЗДАТЕЛЯХ", "НАСТРОЙКИ", "ВЫХОД"];

    private int previewPlayers;

    public GameApp(string? screenshots = null)
    {
        this.screenshots = screenshots;
        config = DataFiles.Read<GameConfig>(Path.Combine(DataFiles.Root, "game.json"));
        settings = DataFiles.Read<UserSettings>(Path.Combine(DataFiles.Root, "settings.json"));
        float scale = Math.Min(1f, Math.Min(VideoMode.DesktopMode.Width / 1040f, VideoMode.DesktopMode.Height / 910f));
        window = new RenderWindow(new VideoMode((uint)(1000 * scale), (uint)(830 * scale)), "Battle City — этап " + config.Stage, Styles.Titlebar | Styles.Close);
        using var view = new View(new FloatRect(0, 0, 1000, 830));
        window.SetView(view);
        window.SetVerticalSyncEnabled(true);
        window.SetKeyRepeatEnabled(false);
        draw = new Renderer(window, Path.Combine(DataFiles.Root, "fonts", "Game.ttf"));
        draw.GamePlayerColor = index => settings.Players[index].Color;
        window.Closed += (_, _) => AskExit();
        window.KeyPressed += (_, e) => OnKey(e.Code);
        window.MouseMoved += (_, e) =>
        {
            Vector2f point = window.MapPixelToCoords(new Vector2i(e.X, e.Y));
            OnMouseMove((int)point.X, (int)point.Y);
        };
        window.MouseButtonPressed += (_, e) =>
        {
            Vector2f point = window.MapPixelToCoords(new Vector2i(e.X, e.Y));
            if (e.Button == Mouse.Button.Left) OnClick((int)point.X, (int)point.Y);
        };
    }

    public void Run()
    {
        using var clock = new Clock();
        while (window.IsOpen)
        {
            float elapsed = Math.Min(clock.Restart().AsSeconds(), 0.1f);
            window.DispatchEvents();
            if (!window.IsOpen) break;
            if (screenshots != null) { elapsed = 0.1f; SmokeBeforeFrame(); }

            Render();
            window.Display();
            if (screenshots != null) SmokeAfterFrame();
        }
    }

    private void StartGame(int count)
    {
        previewPlayers = count;
        screen = Screen.Preview;
    }

    private void OnKey(Keyboard.Key key)
    {


        if (screen is Screen.About or Screen.Settings or Screen.Preview)
        {
            if (key is Keyboard.Key.Enter or Keyboard.Key.Escape) { screen = Screen.Menu; selected = 0; }
            return;
        }

        if (screen == Screen.ExitConfirm)
        {
            if (key is Keyboard.Key.Left or Keyboard.Key.Right or Keyboard.Key.Up or Keyboard.Key.Down) selected = 1 - selected;
            if (key == Keyboard.Key.Escape) { screen = returnScreen; selected = 0; }
            if (key == Keyboard.Key.Enter) Confirm();
            return;
        }

        if (screen == Screen.Menu && key == Keyboard.Key.Escape) { AskExit(); return; }
        int count = menu.Length;
        if (key == Keyboard.Key.Up) selected = (selected + count - 1) % count;
        if (key == Keyboard.Key.Down) selected = (selected + 1) % count;
        if (key == Keyboard.Key.Enter) Activate();
    }

    private void Activate()
    {
        if (screen == Screen.Menu)
        {
            switch (selected)
            {
                case 0: StartGame(1); break;
                case 1: StartGame(2); break;
                case 2: screen = Screen.About; break;
                case 3: screen = Screen.Settings; break;
                case 4: AskExit(); break;
            }
        }

    }

    private void AskExit()
    {
        if (screen == Screen.ExitConfirm) return;
        returnScreen = screen;
        screen = Screen.ExitConfirm;
        selected = 0;
    }

    private void Confirm()
    {
        if (selected == 1) window.Close();
        else { screen = returnScreen; selected = 0; }
    }

    private void OnMouseMove(int x, int y)
    {
        if (screen == Screen.Menu && x >= 290 && x <= 760 && y >= 270 && y < 620) selected = Math.Clamp((y - 270) / 70, 0, 4);
        if (screen == Screen.ExitConfirm && y >= 450 && y <= 505) selected = x < 500 ? 0 : 1;

    }
    private void OnClick(int x, int y)
    {
        OnMouseMove(x, y);
        if (screen == Screen.Menu && x >= 290 && x <= 760 && y >= 270 && y < 620) Activate();
        else if (screen == Screen.ExitConfirm && x >= 310 && x <= 690 && y >= 450 && y <= 505) Confirm();

        else if (screen == Screen.About && y >= 690 && y <= 760) OnKey(Keyboard.Key.Enter);

    }

    private void Render()
    {
        draw.Begin();

        switch (screen)
        {
            case Screen.Menu: DrawMenu(); break;
            case Screen.About: DrawAbout(); break;
            case Screen.ExitConfirm: DrawConfirm(); break;
            case Screen.Preview:
                draw.Center(previewPlayers == 1 ? "1 PLAYER" : "2 PLAYERS", 220, 38, Renderer.Gold);
                draw.Center("Режим выбран. Игровое поле добавляется на шаге 02.", 360, 18, Renderer.White);
                draw.Center("ENTER / ESC — ГЛАВНОЕ МЕНЮ", 690, 20, Renderer.Muted);
                break;
            case Screen.Settings:
                draw.Center("НАСТРОЙКИ", 220, 38, Renderer.Gold);
                draw.Center("Редактирование настроек добавляется на шаге 02.", 360, 18, Renderer.White);
                draw.Center("ENTER / ESC — ГЛАВНОЕ МЕНЮ", 690, 20, Renderer.Muted);
                break;


        }
    }

    private void DrawMenu()
    {
        draw.BackgroundTanks();
        draw.Label("C# / SFML.NET", 60, 42, 15, Renderer.Muted);
        draw.Label("ЭТАП " + config.Stage.ToString("00"), 828, 42, 15, Renderer.Gold);
        draw.Center("BATTLE CITY", 112, 64, Renderer.Gold);
        draw.Center("ЗАЩИТИ ШТАБ. ОСТАНОВИ ПРОТИВНИКА.", 205, 17, Renderer.White);
        for (int i = 0; i < menu.Length; i++) draw.MenuButton(menu[i], i, selected, 270 + i * 70, 470);
        draw.Center("ШАГ 01 • ОКНО И ГЛАВНОЕ МЕНЮ", 669, 17, Renderer.Muted);
        draw.Center("↑ ↓  ВЫБОР     ENTER  ПОДТВЕРДИТЬ     МЫШЬ", 740, 16, Renderer.Muted);
        draw.Label("УЧЕБНЫЙ ПРОЕКТ", 60, 790, 12, Renderer.Muted);
        draw.Label("ЛОКАЛЬНАЯ ИГРА НА ОДНОЙ КЛАВИАТУРЕ", 603, 790, 12, Renderer.Muted);
    }

    private void DrawAbout()
    {
        draw.Center("О СОЗДАТЕЛЯХ", 90, 38, Renderer.Gold);
        draw.Panel(130, 204, 740, 390);
        for (int i = 0; i < config.Creators.Length; i++) draw.Center(config.Creators[i], 250 + i * 45, 20, Renderer.White);
        draw.Center("C# • SFML.NET • учебный проект", 462, 19, Renderer.Gold);
        draw.Center("Промежуточный снимок поэтапной разработки.", 516, 18, Renderer.Muted);
        draw.Button("ENTER / ESC — ГЛАВНОЕ МЕНЮ", 250, 690, 500, true);
    }

    private void DrawConfirm()
    {
        draw.Overlay(); draw.Panel(200, 280, 600, 280);
        draw.Center("ВЫЙТИ ИЗ ИГРЫ?", 318, 27, Renderer.Gold);
        draw.Button("НЕТ", 310, 450, 170, selected == 0);
        draw.Button("ДА", 520, 450, 170, selected == 1);
    }

    // Режим проверки создаёт настоящее окно, сохраняет кадры и закрывается сам.
    private void SmokeBeforeFrame()
    {
        switch (smokeFrame)
        {
            case 20: StartGame(1); break;

            case 70: screen = Screen.Settings; break;
            case 90: StartGame(2); break;

            case 150: screen = Screen.About; break;
            case 170: AskExit(); break;
        }
    }

    private void SmokeAfterFrame()
    {
        string? name = smokeFrame switch
        {
            10 => "01-menu", 45 => "02-game", 80 => "04-settings",
            120 => "05-coop", 160 => "07-about", 180 => "08-exit", _ => null
        };
        if (name != null)
        {
            using var texture = new Texture(window.Size.X, window.Size.Y);
            texture.Update(window);
            using var frame = texture.CopyToImage();
            frame.SaveToFile(Path.Combine(screenshots!, name + ".png"));
        }
        if (++smokeFrame > 185) window.Close();
    }

    public void Dispose() { draw.Dispose(); window.Dispose(); }
}