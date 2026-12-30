using Blackjack21.Models;

namespace Blackjack21.Systems;

public static class LanLoc
{
    private static string T(string pt, string en, string de, string ru) => Loc.Current switch
    {
        GameLanguage.En => en,
        GameLanguage.De => de,
        GameLanguage.Ru => ru,
        _ => pt
    };

    public static string MenuLanBtn => T("MODO LAN (2P)", "LAN MODE (2P)", "LAN-MODUS (2P)", "LAN РЕЖИМ (2И)");
    public static string LobbyTitle => T("COFRE VIP — MODO LAN (2 JOGADORES)", "VIP VAULT — LAN MODE (2 PLAYERS)", "VIP-TRESOR — LAN (2 SPIELER)", "VIP-СЕЙФ — LAN (2 ИГРОКА)");
    public static string LobbyYourName => T("SEU NOME", "YOUR NAME", "DEIN NAME", "ВАШЕ ИМЯ");
    public static string LobbyHostBtn => T("CRIAR SALA (HOST)", "CREATE ROOM (HOST)", "RAUM ERSTELLEN (HOST)", "СОЗДАТЬ (ХОСТ)");
    public static string LobbyHostStop => T("CANCELAR SALA", "CLOSE ROOM", "RAUM SCHLIESSEN", "ЗАКРЫТЬ");
    public static string LobbyJoinBtn => T("ENTRAR NA SALA", "JOIN ROOM", "BEITRETEN", "ВОЙТИ");
    public static string LobbyIpLabel => T("IP DO HOST (127.0.0.1 para mesmo PC)", "HOST IP (127.0.0.1 for same PC)", "HOST-IP (127.0.0.1 für selben PC)", "IP ХОСТА (127.0.0.1 для 1 ПК)");
    public static string LobbyLocalIps => T("Seu IP na rede:", "Your LAN IP:", "Deine LAN-IP:", "Ваш LAN IP:");
    public static string LobbyFound => T("Salas detectadas:", "Rooms found:", "Gefundene Räume:", "Найдено комнат:");
    public static string LobbyNoRooms => T("Nenhuma sala detectada ainda (use IP se for VPN).", "No rooms found yet (type IP for VPN).", "Noch kein Raum gefunden (IP bei VPN nutzen).", "Комнат нет (введите IP для VPN).");
    public static string LobbyBack => T("VOLTAR [Esc]", "BACK [Esc]", "ZURÜCK [Esc]", "НАЗАД [Esc]");
    public static string LobbyWaitingClient => T("Aguardando Jogador 2 entrar...", "Waiting for Player 2 to join...", "Warte auf Spieler 2...", "Ожидание Игрока 2...");
    public static string LobbyConnecting => T("Conectando...", "Connecting...", "Verbinde...", "Подключение...");
    public static string LobbyMapFallback => T("Mapa Cofre não gerado ainda — usando sala Solo.", "Vault map not generated yet — using Solo room.", "Tresor-Karte fehlt — nutze Solo-Raum.", "Карта Сейфа не создана — Solo-комната.");
    public static string LobbyDisconnected => T("Conexão encerrada.", "Connection closed.", "Verbindung getrennt.", "Соединение закрыто.");
    public static string LobbyConnectError(string err) => T($"Erro: {err}", $"Error: {err}", $"Fehler: {err}", $"Ошибка: {err}");

    public static string ReadyBtn(bool ready) => ready
        ? T("PRONTO! (aguardando)", "READY! (waiting)", "BEREIT! (warte)", "ГОТОВ! (ждём)")
        : T("PRONTO [Space]", "READY [Space]", "BEREIT [Space]", "ГОТОВ [Space]");

    public static string TurnWaiting => T("AGUARDANDO P2", "WAITING FOR P2", "WARTE AUF S2", "ЖДЁМ И2");
    public static string TurnBetting => T("FAÇAM AS APOSTAS", "PLACE YOUR BETS", "EINSÄTZE MACHEN", "СТАВКИ");
    public static string TurnP1(string n) => T($"VEZ DE {n}", $"{n}'S TURN", $"{n} IST DRAN", $"ХОД: {n}");
    public static string TurnP2(string n) => T($"VEZ DE {n}", $"{n}'S TURN", $"{n} IST DRAN", $"ХОД: {n}");
    public static string TurnRobot => T("VEZ DO KAI-21", "KAI-21'S TURN", "KAI-21 IST DRAN", "ХОД KAI-21");
    public static string TurnRes => T("RESULTADO", "RESULT", "ERGEBNIS", "ИТОГ");
    public static string WaitOtherBet => T("Aguardando o outro jogador confirmar...", "Waiting for the other player...", "Warte auf anderen Spieler...", "Ожидание второго игрока...");
    public static string WaitOtherTurn(string name) => T($"Aguardando jogada de {name}...", $"Waiting for {name}'s move...", $"Warte auf {name}...", $"Ходит {name}...");
    public static string WaitRobot => T("KAI-21 está jogando...", "KAI-21 is playing...", "KAI-21 spielt...", "KAI-21 играет...");
    public static string NextReady(bool r1, bool r2) =>
        T($"PRÓXIMA [Space]  (P1:{(r1 ? "OK" : "..")} P2:{(r2 ? "OK" : "..")})",
          $"NEXT [Space]  (P1:{(r1 ? "OK" : "..")} P2:{(r2 ? "OK" : "..")})",
          $"WEITER [Space]  (S1:{(r1 ? "OK" : "..")} S2:{(r2 ? "OK" : "..")})",
          $"ДАЛЕЕ [Space]  (И1:{(r1 ? "OK" : "..")} И2:{(r2 ? "OK" : "..")})");

    public static string RematchBtn => T("REVANCHE [Space]", "REMATCH [Space]", "REVANCHE [Space]", "РЕВАНШ [Space]");
    public static string RematchWaitHost => T("Aguardando o Host iniciar revanche...", "Waiting for Host to rematch...", "Warte auf Host-Revanche...", "Ждём реванш от Хоста...");
    public static string LeaveBtn => T("SAIR", "EXIT", "MENÜ", "ВЫХОД");
    public static string BankWait(string name) => T($"Aguardando decisão do banco ({name})...", $"Waiting for {name}'s bank choice...", $"Warte auf Bank-Wahl ({name})...", $"Ждём решение банка ({name})...");
    public static string RoundTag(int r) => T($"Rod.{r}", $"R.{r}", $"Rd.{r}", $"Р.{r}");
    public static string YouBadge => T("VOCÊ", "YOU", "DU", "ВЫ");
    public static string CamTag(string k) => k switch
    {
        "Mesa" => T("Mesa", "Table", "Tisch", "Стол"),
        "P1" => "P1",
        "P2" => "P2",
        "Geral" => T("Geral", "Wide", "Total", "Общий"),
        _ => "KAI-21"
    };
    public static string WelcomeVault => T("Bem-vindos ao Cofre VIP. Dois contra KAI-21.", "Welcome to the VIP Vault. Two vs KAI-21.", "Willkommen im VIP-Tresor. Zwei gegen KAI-21.", "Добро пожаловать в VIP-Сейф. Двое против KAI-21.");
    public static string P2Joined(string name) => T($"{name} entrou na mesa!", $"{name} joined the table!", $"{name} ist am Tisch!", $"{name} за столом!");
    public static string VictimDeath(string name, DeathReason reason) => $"{name}: {Loc.DeathReasonText(reason)}";
    public static string ReadyMark(bool r) => r ? "✓" : "...";
    public static string ShortOutcome(RoundOutcome o) => o switch
    {
        RoundOutcome.PlayerBlackjack => "BJ!",
        RoundOutcome.PlayerFiveCardWin => "5C!",
        RoundOutcome.PlayerWin => T("VITÓRIA", "WIN", "SIEG", "ПОБЕДА"),
        RoundOutcome.RobotBust => T("VITÓRIA", "WIN", "SIEG", "ПОБЕДА"),
        RoundOutcome.Push => T("EMPATE", "PUSH", "REMIS", "НИЧЬЯ"),
        RoundOutcome.PlayerBust => "BUST",
        RoundOutcome.RobotWin => T("DERROTA", "LOSS", "VERLUST", "ПРОИГРЫШ"),
        _ => ""
    };
}