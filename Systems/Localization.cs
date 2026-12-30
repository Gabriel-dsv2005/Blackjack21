using Blackjack21.Graphics;
using Blackjack21.Models;

namespace Blackjack21.Systems;

public static class Loc
{
    public static GameLanguage Current { get; private set; } = GameLanguage.Pt;

    public static void SetLanguage(GameLanguage lang) => Current = lang;

    public static GameLanguage CycleLanguage()
    {
        Current = (GameLanguage)(((int)Current + 1) % 4);
        return Current;
    }

    public static string Code => Current switch
    {
        GameLanguage.En => "en",
        GameLanguage.De => "de",
        GameLanguage.Ru => "ru",
        _ => "pt"
    };

    public static string ShortCode => Code.ToUpperInvariant();

    public static string LanguageName => Current switch
    {
        GameLanguage.En => "English",
        GameLanguage.De => "Deutsch",
        GameLanguage.Ru => "Русский",
        _ => "Português"
    };

    private static string T(string pt, string en, string de, string ru) => Current switch
    {
        GameLanguage.En => en,
        GameLanguage.De => de,
        GameLanguage.Ru => ru,
        _ => pt
    };

    // Menu principal
    public static string MenuSubtitle => T("MESA DE TERROR 3D", "3D HORROR TABLE", "3D-HORRORTISCH", "3D-СТОЛ УЖАСОВ");
    public static string MenuPlay => T("JOGAR [Space]", "PLAY [Space]", "SPIELEN [Space]", "ИГРАТЬ [Space]");
    public static string MenuResume => T("CONTINUAR [Esc]", "RESUME [Esc]", "WEITER [Esc]", "ПРОДОЛЖИТЬ [Esc]");
    public static string MenuNewMatch => T("NOVA PARTIDA", "NEW MATCH", "NEUES SPIEL", "НОВАЯ ИГРА");
    public static string MenuLanguageLabel => T("IDIOMA [G]", "LANGUAGE [G]", "SPRACHE [G]", "ЯЗЫК [G]");
    public static string MenuQuit => T("SAIR", "QUIT", "BEENDEN", "ВЫХОД");
    public static string MenuFooter => T("[Tab] Câmera  •  [L] Luz  •  [Shift+K] Morte", "[Tab] Camera  •  [L] Light  •  [Shift+K] Death", "[Tab] Kamera  •  [L] Licht  •  [Shift+K] Tod", "[Tab] Камера  •  [L] Свет  •  [Shift+K] Смерть");
    public static string BtnMenu => T("MENU [Esc]", "MENU [Esc]", "MENÜ [Esc]", "МЕНЮ [Esc]");

    // Estatisticas e cabecalho
    public static string Chips => T("FICHAS", "CHIPS", "CHIPS", "ФИШКИ");
    public static string BetLabel(int amount, bool double2x) =>
        T($"Aposta: {amount}", $"Bet: {amount}", $"Einsatz: {amount}", $"Ставка: {amount}") + (double2x ? " (2x)" : "");
    public static string DeckLabel(int count) => T($"Monte: {count}", $"Deck: {count}", $"Stapel: {count}", $"Колода: {count}");
    public static string WinsLosses(int v, int d) => T($"V:{v}  D:{d}", $"W:{v}  L:{d}", $"S:{v}  N:{d}", $"П:{v}  Пр:{d}");
    public static string Streak(int s) => T($"Seq: {s}", $"Streak: {s}", $"Serie: {s}", $"Серия: {s}");
    public static string You => T("VOCÊ", "YOU", "DU", "ВЫ");
    public static string SoftTag => T("suave", "soft", "weich", "мягк.");
    public static string YourHand => T("Sua mão", "Your hand", "Deine Hand", "Ваша рука");

    // Botoes de audio / IA / Luz
    public static string SfxBtn(bool on) => on ? "SFX ON" : "SFX --";
    public static string VoiceBtn(bool on) => T(on ? "VOZ ON" : "VOZ --", on ? "VOICE ON" : "VOICE --", on ? "STIMME" : "STUMM", on ? "ГОЛОС" : "ВЫКЛ");
    public static string MusicBtn(bool on) => T(on ? "MÚS [M]" : "MÚS OFF", on ? "MUS [M]" : "MUS OFF", on ? "MUS [M]" : "MUS AUS", on ? "МУЗ [M]" : "МУЗ --");
    public static string AiBtn(AiDifficulty d) => T($"IA: {AiLabel(d)} [F]", $"AI: {AiLabel(d)} [F]", $"KI: {AiLabel(d)} [F]", $"ИИ: {AiLabel(d)} [F]");
    public static string LightBtn(HorrorMode m) => $"{HorrorModeLabel(m)} [L]";

    public static string AiLabel(AiDifficulty d) => d switch
    {
        AiDifficulty.Justo => T("Justo", "Fair", "Fair", "Честный"),
        AiDifficulty.Mestre => T("Mestre", "Master", "Meister", "Мастер"),
        _ => T("Estrategista", "Strategist", "Stratege", "Стратег")
    };

    public static string HorrorModeLabel(HorrorMode m) => m switch
    {
        HorrorMode.Classic => T("Clássico", "Classic", "Klassik", "Классика"),
        HorrorMode.Nightmare => T("Pesadelo", "Nightmare", "Albtraum", "Кошмар"),
        _ => T("Terror", "Horror", "Horror", "Хоррор")
    };

    public static string CameraLabel(string key) => key switch
    {
        "Mesa" => T("Mesa", "Table", "Tisch", "Стол"),
        "Cartas" => T("Cartas", "Cards", "Karten", "Карты"),
        "Geral" => T("Geral", "Wide", "Total", "Общий"),
        _ => "KAI-21"
    };

    public static string MoodLabel(RobotMood mood) => mood switch
    {
        RobotMood.Thinking => T("Pensando", "Thinking", "Denkt", "Думает"),
        RobotMood.Confident => T("Confiante", "Confident", "Sicher", "Уверен"),
        RobotMood.Surprised => T("Surpreso", "Surprised", "Erstaunt", "Удивлён"),
        RobotMood.Alert => T("Alerta", "Alert", "Alarm", "Тревога"),
        _ => T("Calmo", "Calm", "Ruhig", "Спокоен")
    };

    // Acoes principais
    public static string BtnDeal => T("APOSTAR & JOGAR [Space]", "DEAL [Space]", "GEBEN [Space]", "РАЗДАТЬ [Space]");
    public static string BtnHit => T("COMPRAR [H]", "HIT [H]", "KARTE [H]", "ЕЩЁ [H]");
    public static string BtnStand => T("PARAR [S]", "STAND [S]", "HALTEN [S]", "СТОП [S]");
    public static string BtnDouble => T("DOBRAR [D]", "DOUBLE [D]", "DOPPELN [D]", "УДВОИТЬ [D]");
    public static string BtnSwap => T("TROCAR [2]", "SWAP [2]", "TAUSCH [2]", "ЗАМЕНА [2]");
    public static string BtnNextRound => T("PRÓXIMA RODADA [Space]", "NEXT ROUND [Space]", "NÄCHSTE RUNDE [Space]", "СЛЕД. РАУНД [Space]");
    public static string BtnRestart => T("RECOMEÇAR [R]", "RESTART [R]", "NEUSTART [R]", "ЗАНОВО [R]");
    public static string NextCard => T("PRÓXIMA CARTA", "NEXT CARD", "NÄCHSTE KARTE", "СЛЕД. КАРТА");
    public static string CardValueAce => T("Valor: 1 ou 11", "Value: 1 or 11", "Wert: 1 oder 11", "Цена: 1 или 11");
    public static string CardValuePts(int pts) => T($"Valor: {pts} pts", $"Value: {pts} pts", $"Wert: {pts} Pkt.", $"Цена: {pts} очк.");

    // Banco e morte
    public static string DebtBadge(int debt) => T($"DÍVIDA: {debt}", $"DEBT: {debt}", $"SCHULD: {debt}", $"ДОЛГ: {debt}");
    public static string DebtDueNow => T("COBRANÇA AGORA!", "DUE NOW!", "JETZT FÄLLIG!", "СРОК ВЫШЕЛ!");
    public static string DebtRounds(int n) => T($"Prazo: {n} rod.", $"Due in {n} rds", $"Frist: {n} Rdn.", $"Срок: {n} раунд.");
    public static string BtnRepay => T("QUITAR [B]", "REPAY [B]", "ZAHLEN [B]", "ВЕРНУТЬ [B]");

    public static string BankTitle => T("CONTRATO DO BANCO", "BANK CONTRACT", "BANKVERTRAG", "КОНТРАКТ БАНКА");
    public static string BankOfferTerms(int amount, int debt, int pct) =>
        T($"+{amount} fichas agora  •  Dívida: {debt} (+{pct}%)",
          $"+{amount} chips now  •  Debt: {debt} (+{pct}%)",
          $"+{amount} Chips jetzt  •  Schuld: {debt} (+{pct}%)",
          $"+{amount} фишек  •  Долг: {debt} (+{pct}%)");
    public static string BankOfferMeta(int rounds, int left, int max) =>
        T($"Prazo: {rounds} rodadas  •  Créditos restantes: {left}/{max}",
          $"Term: {rounds} rounds  •  Loans left: {left}/{max}",
          $"Frist: {rounds} Runden  •  Kredite übrig: {left}/{max}",
          $"Срок: {rounds} раунд.  •  Кредиты: {left}/{max}");
    public static string BankWarning => T("Recusar ou não pagar significa o fim.", "Refuse or default, and it ends here.", "Ablehnen oder Ausfall bedeutet das Ende.", "Отказ или просрочка — конец.");
    public static string BankAccept(int amount) => T($"ACEITAR (+{amount}) [Space]", $"ACCEPT (+{amount}) [Space]", $"ANNEHMEN (+{amount}) [Space]", $"ПРИНЯТЬ (+{amount}) [Space]");
    public static string BankRefuse => T("RECUSAR [Backspace]", "REFUSE [Backspace]", "ABLEHNEN [Backspace]", "ОТКАЗ [Backspace]");

    public static string YouDied => T("VOCÊ MORREU", "YOU DIED", "DU BIST TOT", "ВЫ ПОГИБЛИ");
    public static string GameOverTitle => T("FIM DE PARTIDA", "GAME OVER", "SPIEL VORBEI", "КОНЕЦ ИГРЫ");
    public static string StatsLine(int rounds, int best, int peak) =>
        T($"Rodadas: {rounds}  •  Melhor Seq.: {best}  •  Pico: {peak}",
          $"Rounds: {rounds}  •  Best Streak: {best}  •  Peak: {peak}",
          $"Runden: {rounds}  •  Beste Serie: {best}  •  Spitze: {peak}",
          $"Раунды: {rounds}  •  Лучш. серия: {best}  •  Пик: {peak}");
    public static string DeltaChips(int d)
    {
        string sign = d > 0 ? $"+{d}" : d < 0 ? $"{d}" : "±0";
        return T($"{sign} fichas", $"{sign} chips", $"{sign} Chips", $"{sign} фишек");
    }

    public static string DeathReasonText(DeathReason reason) => reason switch
    {
        DeathReason.RefusedBank => T("Você recusou o contrato do banco.", "You refused the bank contract.", "Du hast den Bankvertrag abgelehnt.", "Вы отказались от контракта банка."),
        DeathReason.DebtDefault => T("Prazo esgotado. Dívida não paga.", "Time expired. Debt unpaid.", "Frist abgelaufen. Schuld unbezahlt.", "Срок истёк. Долг не погашен."),
        DeathReason.BankruptMaxLoans => T("Sem fichas e sem crédito restante.", "Out of chips and credit.", "Keine Chips und kein Kredit mehr.", "Нет фишек и кредитов."),
        DeathReason.TestPreview => T("Prévia da execução do KAI-21.", "KAI-21 execution preview.", "Vorschau der KAI-21-Exekution.", "Превью казни KAI-21."),
        _ => T("Fim de linha.", "End of the line.", "Endstation.", "Конец пути.")
    };

    public static string OutcomeTitle(RoundOutcome outcome) => outcome switch
    {
        RoundOutcome.PlayerBlackjack => T("BLACKJACK NATURAL!", "NATURAL BLACKJACK!", "NATÜRLICHES BLACKJACK!", "НАТУРАЛЬНЫЙ БЛЭКДЖЕК!"),
        RoundOutcome.PlayerFiveCardWin => T("5 CARTAS! VITÓRIA ESPECIAL!", "5-CARD CHARLIE! SPECIAL WIN!", "5 KARTEN! SONDERGEWINN!", "5 КАРТ! ОСОБАЯ ПОБЕДА!"),
        RoundOutcome.PlayerWin => T("VOCÊ VENCEU!", "YOU WIN!", "DU GEWINNST!", "ВЫ ПОБЕДИЛИ!"),
        RoundOutcome.RobotBust => T("ROBÔ ESTOUROU! VITÓRIA!", "KAI-21 BUSTED! YOU WIN!", "KAI-21 ÜBERKAUFT! SIEG!", "У KAI-21 ПЕРЕБОР! ПОБЕДА!"),
        RoundOutcome.Push => T("EMPATE (APOSTA DEVOLVIDA)", "PUSH (BET RETURNED)", "UNENTSCHIEDEN (EINSATZ ZURÜCK)", "НИЧЬЯ (СТАВКА ВОЗВРАЩЕНА)"),
        RoundOutcome.PlayerBust => T("ESTOUROU (PASSOU DE 21)", "BUST (OVER 21)", "ÜBERKAUFT (ÜBER 21)", "ПЕРЕБОР (БОЛЬШЕ 21)"),
        RoundOutcome.RobotWin => T("KAI-21 VENCEU", "KAI-21 WINS", "KAI-21 GEWINNT", "ПОБЕДА KAI-21"),
        _ => ""
    };

    // Coringas
    public static string ActiveTag => T("ATIVO", "ACTIVE", "AKTIV", "АКТИВЕН");
    public static string RechargeTag(int cost) => T($"Recarga: {cost}", $"Recharge: {cost}", $"Aufladen: {cost}", $"Заряд: {cost}");

    public static string JokerTitle(JokerType type) => type switch
    {
        JokerType.Kurama => T("Kurama", "Kurama", "Kurama", "Курама"),
        JokerType.Orochimaru => T("Orochimaru", "Orochimaru", "Orochimaru", "Орочимару"),
        JokerType.Gaara => T("Gaara", "Gaara", "Gaara", "Гаара"),
        _ => T("Itachi", "Itachi", "Itachi", "Итачи")
    };

    public static string JokerShort(JokerType type) => type switch
    {
        JokerType.Kurama => T("2x Prêmio", "2x Payout", "2x Gewinn", "2x Награда"),
        JokerType.Orochimaru => T("Trocar Carta", "Swap Card", "Karte tauschen", "Замена карты"),
        JokerType.Gaara => T("Escudo Bust", "Bust Shield", "Bust-Schild", "Щит перебора"),
        _ => T("Espiar", "Peek", "Spähen", "Взгляд")
    };

    public static string JokerDesc(JokerType type) => type switch
    {
        JokerType.Kurama => T("Dobra o lucro se você vencer esta rodada (sem dobrar a perda).",
                              "Doubles profit if you win this round (loss stays normal).",
                              "Verdoppelt den Gewinn bei Sieg (Verlust bleibt gleich).",
                              "Удваивает прибыль при победе (потеря не растёт)."),
        JokerType.Orochimaru => T("Descarta a carta selecionada (ou a última) e compra outra.",
                                  "Discards the selected (or last) card and draws a new one.",
                                  "Wirft die gewählte (oder letzte) Karte ab und zieht neu.",
                                  "Сбрасывает выбранную (или последнюю) карту и тянет новую."),
        JokerType.Gaara => T("Anula o próximo estouro: descarta a carta acima de 21.",
                             "Cancels the next bust by discarding the card over 21.",
                             "Verhindert den nächsten Bust und wirft die Karte ab.",
                             "Отменяет следующий перебор и сбрасывает карту."),
        _ => T("Revela a carta oculta do robô e a próxima carta do baralho.",
               "Reveals KAI-21's hole card and the next deck card.",
               "Zeigt die verdeckte Karte und die nächste im Stapel.",
               "Открывает скрытую карту KAI-21 и верх колоды.")
    };

    // Tooltips 3D
    public static string TipJokerRecharge(JokerType t, int cost) => T($"{JokerTitle(t)} • Clique: Recarregar ({cost})", $"{JokerTitle(t)} • Click: Recharge ({cost})", $"{JokerTitle(t)} • Klick: Aufladen ({cost})", $"{JokerTitle(t)} • Клик: Зарядить ({cost})");
    public static string TipJokerUse(JokerType t) => $"{JokerTitle(t)} • {JokerShort(t)}";
    public static string TipCardSelected(string name) => T($"{name} (Selecionada)", $"{name} (Selected)", $"{name} (Gewählt)", $"{name} (Выбрана)");
    public static string TipCardSelect(string name) => T($"{name} • Clique: Selecionar", $"{name} • Click: Select", $"{name} • Klick: Wählen", $"{name} • Клик: Выбрать");
    public static string TipCardInspect(string name) => T($"{name} (KAI-21) • Clique: Ver", $"{name} (KAI-21) • Click: Inspect", $"{name} (KAI-21) • Klick: Ansehen", $"{name} (KAI-21) • Клик: Осмотреть");
    public static string TipDeckDeal => T("Baralho • Clique: Distribuir", "Deck • Click: Deal", "Stapel • Klick: Geben", "Колода • Клик: Раздать");
    public static string TipDeckHit(int rem) => T($"Baralho ({rem}) • Clique: Comprar", $"Deck ({rem}) • Click: Hit", $"Stapel ({rem}) • Klick: Karte", $"Колода ({rem}) • Клик: Взять");
    public static string TipDeckCount(int rem) => T($"Baralho ({rem} cartas)", $"Deck ({rem} cards)", $"Stapel ({rem} Karten)", $"Колода ({rem} карт)");

    // Dicas da IA
    public static string HintStrong => T("Dica IA: mão forte — parar parece excelente.", "AI Hint: strong hand — standing looks great.", "KI-Tipp: starke Hand — Halten ist stark.", "Подсказка ИИ: сильная рука — лучше стоп.");
    public static string HintZeroRisk => T("Dica IA: risco zero de estourar — pode comprar!", "AI Hint: zero bust risk — safe to hit!", "KI-Tipp: kein Bust-Risiko — Karte nehmen!", "Подсказка ИИ: риск перебора нулевой — берите!");
    public static string HintSoftAce => T("Dica IA: Ás flexível te protege — vale arriscar.", "AI Hint: soft Ace protects you — worth hitting.", "KI-Tipp: weiches Ass schützt — Risiko lohnt.", "Подсказка ИИ: мягкий туз страхует — можно рискнуть.");
    public static string HintHighBust(float p) => T($"Dica IA: bust provável ({p * 100f:0}%) — melhor parar.", $"AI Hint: likely bust ({p * 100f:0}%) — better stand.", $"KI-Tipp: hoher Bust ({p * 100f:0}%) — lieber halten.", $"Подсказка ИИ: высокий риск ({p * 100f:0}%) — лучше стоп.");
    public static string HintBustChance(float p) => T($"Dica IA: risco de estouro em ~{p * 100f:0}% neste baralho.", $"AI Hint: bust chance ~{p * 100f:0}% with this deck.", $"KI-Tipp: Bust-Risiko ~{p * 100f:0}% im Deck.", $"Подсказка ИИ: риск перебора ~{p * 100f:0}% в колоде.");

    // Toasts
    public static string ToastLoanTaken(int amt, int debt) => T($"Empréstimo: +{amt} (deve {debt})", $"Loan: +{amt} (owe {debt})", $"Kredit: +{amt} (Schuld {debt})", $"Кредит: +{amt} (долг {debt})");
    public static string ToastNeedChips(int debt) => T($"Você precisa de {debt} fichas!", $"You need {debt} chips!", $"Du brauchst {debt} Chips!", $"Нужно {debt} фишек!");
    public static string ToastDebtPaid => T("Dívida quitada com o banco!", "Bank debt repaid!", "Bankschuld bezahlt!", "Долг банку погашен!");
    public static string ToastBankAutoPaid => T("Banco cobrou a dívida!", "Bank collected the debt!", "Bank hat Schuld abgebucht!", "Банк списал долг!");
    public static string ToastDebtWarning(int debt) => T($"Última rodada! Dívida: {debt}", $"Final round! Debt: {debt}", $"Letzte Runde! Schuld: {debt}", $"Последний раунд! Долг: {debt}");
    public static string ToastReshuffled => T("Baralho embaralhado!", "Deck reshuffled!", "Deck neu gemischt!", "Колода перемешана!");
    public static string ToastDoubled(int bet) => T($"Aposta dobrada para {bet}!", $"Bet doubled to {bet}!", $"Einsatz verdoppelt auf {bet}!", $"Ставка удвоена до {bet}!");
    public static string ToastNoCharges(JokerType j) => T($"{JokerTitle(j)} está sem cargas!", $"{JokerTitle(j)} has no charges!", $"{JokerTitle(j)} ohne Ladungen!", $"{JokerTitle(j)}: нет зарядов!");
    public static string ToastKuramaOn => T("Kurama ativa: 2x lucro na vitória!", "Kurama active: 2x win profit!", "Kurama aktiv: 2x Gewinn!", "Курама активна: 2x прибыль!");
    public static string ToastOrochiSwap(string name) => T($"Orochimaru trocou: {name}", $"Orochimaru swapped: {name}", $"Orochimaru tauschte: {name}", $"Орочимару заменил: {name}");
    public static string ToastGaaraOn => T("Escudo de Areia pronto contra estouro!", "Sand Shield ready against bust!", "Sandschild bereit gegen Bust!", "Щит песка готов от перебора!");
    public static string ToastGaaraSaved => T("Escudo de Gaara anulou o estouro!", "Gaara's shield blocked the bust!", "Gaaras Schild blockte den Bust!", "Щит Гаары отменил перебор!");
    public static string ToastItachiOn => T("Itachi revelou a carta oculta e o topo!", "Itachi revealed hole card and top!", "Itachi deckte Karte und Stapel auf!", "Итачи открыл карту и верх!");
    public static string Toast21 => T("21! Vez do KAI-21.", "21! KAI-21's turn.", "21! KAI-21 ist dran.", "21! Ход KAI-21.");
    public static string ToastMasterSwap => T("KAI-21 usou a Cartada do Mestre!", "KAI-21 used Master's Gambit!", "KAI-21 nutzte Meisterzug!", "KAI-21 сделал ход мастера!");
    public static string ToastRecharge(int streak, JokerType j) => T($"Sequência x{streak}! +1 carga em {JokerTitle(j)}", $"Streak x{streak}! +1 charge on {JokerTitle(j)}", $"Serie x{streak}! +1 Ladung: {JokerTitle(j)}", $"Серия x{streak}! +1 заряд: {JokerTitle(j)}");
    public static string ToastBuyCharge(JokerType j, int cost) => T($"+1 carga em {JokerTitle(j)} (-{cost})", $"+1 charge on {JokerTitle(j)} (-{cost})", $"+1 Ladung {JokerTitle(j)} (-{cost})", $"+1 заряд {JokerTitle(j)} (-{cost})");
    public static string ToastLangChanged => T($"Idioma: {LanguageName}", $"Language: {LanguageName}", $"Sprache: {LanguageName}", $"Язык: {LanguageName}");
}