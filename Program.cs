using Blackjack21.Config;
using Blackjack21.Core;
using Blackjack21.Graphics;
using Blackjack21.Models;
using Blackjack21.Systems;
using Blackjack21.UI;
using Raylib_cs;

Raylib.SetConfigFlags(ConfigFlags.Msaa4xHint | ConfigFlags.ResizableWindow);
Raylib.InitWindow(GameConfig.WindowWidth, GameConfig.WindowHeight, GameConfig.WindowTitle);
Raylib.SetExitKey((KeyboardKey)0);
Raylib.SetTargetFPS(60);

using var audio = new AudioManager();
using var assets = new SceneAssets();
using var font = new UiFont();
using var postShader = new HorrorPostShader();
using var lanNet = new LanNetwork();

var atmosphere = new HorrorAtmosphere();
var session = new GameSession(assets.Catalogo, assets.Layout, audio);
var tableRenderer = new TableRenderer(assets);
var hud = new HudRenderer(font);

SceneAssets? lanAssets = null;
LanSession? lanSession = null;
LanTableRenderer? lanTable = null;
var lanHud = new LanHudRenderer(font);
bool lanUsingFallback = false;
var appMode = AppMode.Solo;

void EnsureLanScene()
{
    if (lanSession is not null) return;
    if (SceneAssets.SubFolderReady("lan"))
    {
        lanAssets = new SceneAssets("lan");
        lanUsingFallback = false;
    }
    else
    {
        lanAssets = assets;
        lanUsingFallback = true;
    }
    lanSession = new LanSession(lanAssets.Catalogo, lanAssets.Layout, lanNet, audio);
    lanTable = new LanTableRenderer(lanAssets);
}

while (!Raylib.WindowShouldClose() && !session.RequestQuit)
{
    float dt = Math.Min(Raylib.GetFrameTime(), 0.05f);
    int sw = Raylib.GetScreenWidth();
    int sh = Raylib.GetScreenHeight();

    audio.Update(dt);

    if (Raylib.IsKeyPressed(KeyboardKey.M)) audio.ToggleMusic();
    if (Raylib.IsKeyPressed(KeyboardKey.N)) audio.NextMusicTrack();
    if (Raylib.IsKeyPressed(KeyboardKey.V)) audio.ToggleVoice();
    if (Raylib.IsKeyPressed(KeyboardKey.X)) audio.ToggleSfx();
    if (Raylib.IsKeyPressed(KeyboardKey.LeftBracket)) audio.AdjustMusicVolume(-0.08f);
    if (Raylib.IsKeyPressed(KeyboardKey.RightBracket)) audio.AdjustMusicVolume(+0.08f);

    if (Raylib.IsKeyPressed(KeyboardKey.L))
    {
        bool shift = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
        if (shift) atmosphere.TriggerPreviewScare();
        else atmosphere.CycleMode();
    }

    if (appMode == AppMode.Solo)
    {
        hud.UpdateInput(session, tableRenderer, audio, atmosphere, sw, sh);
        if (session.RequestOpenLan)
        {
            session.RequestOpenLan = false;
            EnsureLanScene();
            lanNet.StartDiscoveryListener();
            appMode = AppMode.LanLobby;
            continue;
        }

        session.HandleKeyboard();
        session.Update(dt);

        float forcedDanger = session.IsKillActive ? session.KillDanger : (session.Bank.HasActiveDebt ? 0.42f : 0f);
        float forcedBlackout = session.IsKillActive ? session.KillBlackout : 0f;
        atmosphere.Update(dt, session.Phase, session.Chips, session.KuramaActive, forcedDanger, forcedBlackout);
        atmosphere.KillFlash = session.KillFlash;

        tableRenderer.Update(dt, session, hud.PointerOverUi, atmosphere);

        Raylib.BeginDrawing();
        postShader.BeginScene(sw, sh, atmosphere.VoidBg);
        tableRenderer.Draw3D(session, atmosphere);
        postShader.EndSceneAndDraw(sw, sh, atmosphere);
        hud.Draw(session, assets, tableRenderer, audio, atmosphere, sw, sh);
        Raylib.EndDrawing();
    }
    else if (appMode == AppMode.LanLobby)
    {
        if (Raylib.IsKeyPressed(KeyboardKey.G)) session.CycleLanguage();

        lanHud.UpdateLobbyInput(lanNet, audio, sw, sh);

        if (Raylib.IsKeyPressed(KeyboardKey.Escape) || lanHud.RequestBackToMenu)
        {
            lanHud.RequestBackToMenu = false;
            lanNet.StopDiscoveryListener();
            lanNet.Disconnect();
            appMode = AppMode.Solo;
            continue;
        }

        if (lanHud.RequestStartHost)
        {
            lanHud.RequestStartHost = false;
            lanNet.StopDiscoveryListener();
            lanNet.StartHost(lanHud.NameInput);
            if (lanNet.Role == LanRole.Host)
            {
                lanSession!.InitMatchNames(lanHud.NameInput);
                appMode = AppMode.LanGame;
                continue;
            }
        }

        if (lanHud.RequestStartClient)
        {
            lanHud.RequestStartClient = false;
            lanNet.StartClient(lanHud.IpInput, lanHud.NameInput);
        }

        if (lanNet.Role == LanRole.Client && lanNet.IsConnected)
        {
            lanNet.StopDiscoveryListener();
            lanSession!.InitMatchNames(lanHud.NameInput);
            appMode = AppMode.LanGame;
            continue;
        }

        lanSession!.Update(dt);
        atmosphere.Update(dt, GamePhase.MainMenu, 1000, false, 0.24f, 0f);
        atmosphere.KillFlash = 0f;
        lanTable!.Update(dt, lanSession, isLobby: true, pointerOverUi: true, atmosphere);

        Raylib.BeginDrawing();
        postShader.BeginScene(sw, sh, atmosphere.VoidBg);
        lanTable.Draw3D(lanSession, atmosphere);
        postShader.EndSceneAndDraw(sw, sh, atmosphere);
        lanHud.DrawLobby(lanNet, lanUsingFallback, sw, sh);
        Raylib.EndDrawing();
    }
    else // AppMode.LanGame
    {
        if (Raylib.IsKeyPressed(KeyboardKey.G)) session.CycleLanguage();

        lanHud.UpdateGameInput(lanSession!, lanTable!, audio, atmosphere, sw, sh);
        if (lanHud.RequestExitLanGame || (!lanSession!.IsKillActive && Raylib.IsKeyPressed(KeyboardKey.Escape)))
        {
            lanHud.RequestExitLanGame = false;
            lanNet.Disconnect();
            lanNet.StartDiscoveryListener();
            appMode = AppMode.LanLobby;
            continue;
        }

        lanSession.HandleKeyboard();
        lanSession.Update(dt);

        if (lanNet.Role == LanRole.Client && lanNet.PeerJustDisconnected)
        {
            lanNet.ClearDisconnectFlag();
            lanNet.Disconnect();
            lanNet.StartDiscoveryListener();
            appMode = AppMode.LanLobby;
            continue;
        }

        float danger = lanSession.IsKillActive ? lanSession.KillDanger : (lanSession.LocalPlayer.Debt > 0 ? 0.42f : 0.14f);
        float blk = lanSession.IsKillActive ? lanSession.KillBlackout : 0f;
        atmosphere.Update(dt, lanSession.Phase == LanPhase.RobotTurn ? GamePhase.RobotTurn : GamePhase.Betting,
            lanSession.LocalPlayer.Chips, lanSession.LocalPlayer.KuramaActive, danger, blk);
        atmosphere.KillFlash = lanSession.KillFlash;

        lanTable!.Update(dt, lanSession, isLobby: false, lanHud.PointerOverUi, atmosphere);

        Raylib.BeginDrawing();
        postShader.BeginScene(sw, sh, atmosphere.VoidBg);
        lanTable.Draw3D(lanSession, atmosphere);
        postShader.EndSceneAndDraw(sw, sh, atmosphere);
        lanHud.DrawGame(lanSession, lanAssets!, lanTable, audio, atmosphere, sw, sh);
        Raylib.EndDrawing();
    }
}

if (lanAssets is not null && !ReferenceEquals(lanAssets, assets))
    lanAssets.Dispose();

Raylib.CloseWindow();