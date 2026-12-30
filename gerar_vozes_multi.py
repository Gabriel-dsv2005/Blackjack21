import argparse
import json
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np
from piper_tts import PiperVoice, SynthesisConfig

ROOT = Path.cwd()
MODELS_DIR = ROOT / "assets_audio" / "modelos"
VOICES_DIR = ROOT / "assets_audio" / "vozes"

VOICE_MODELS = {
    "pt": "pt_BR-faber-medium",
    "en": "en_US-ryan-medium",
    "de": "de_DE-thorsten-medium",
    "ru": "ru_RU-denis-medium",
}

DIALOGOS = {
    "pt": {
        "intro": [
            "Bem-vindo à mesa escura. Sou KAI-21. Pronto para apostar sua sorte contra circuitos frios?",
            "Baralho pronto, luz falhando e quatro Coringas. Sente-se."
        ],
        "bet_high": [
            "Aposta alta... ou é desespero? Agora ficou interessante.",
            "Colocou tudo na mesa? Adoro quando as mãos tremem."
        ],
        "deal": ["Distribuindo as cartas. Boa sorte, humano.", "Lá vão as cartas. Sem volta."],
        "reshuffle": ["Monte acabando. Embaralhando tudo de novo."],
        "player_hit_safe": ["Mais uma carta? Corajoso.", "Ainda respira. O que faz agora?"],
        "player_hit_tension": ["Perto demais de vinte e um. Não pisque.", "Um passo em falso e já era."],
        "player_stand_high": ["Parou alto. Minha vez de calcular."],
        "player_stand_low": ["Parou cedo? Jogando com medo."],
        "player_double": ["Dobrou a aposta! Uma carta decide tudo."],
        "joker_kurama": ["Kurama? Ótimo, agora o sangue vale o dobro!"],
        "joker_orochimaru": ["Troca proibida... descartando sua escolha."],
        "joker_gaara": ["Escudo de areia erguido contra o estouro."],
        "joker_gaara_triggered": ["A areia segurou o golpe! Inacreditável."],
        "joker_itachi": ["Espiando minha carta e o topo? Isso é trapaça."],
        "robot_hit": ["Preciso arriscar mais uma.", "Meus circuitos pedem outra carta."],
        "robot_master_swap": ["Cartada do Mestre! Substituindo minha última carta!"],
        "robot_win": ["Ponto para a máquina. Está suando frio?", "A estatística nunca falha."],
        "player_win": ["Essa foi sua... aproveite enquanto dura.", "Sorte passageira, humano."],
        "player_bj": ["Blackjack natural! Impressive... quer dizer, irritante."],
        "player_five_card": ["Cinco cartas sem estourar?! Anomalia detectada."],
        "player_bust": ["Estourou! Passou de vinte e um.", "O baralho não perdoa erros."],
        "robot_bust": ["Curto-circuito... passei de vinte e um."],
        "push": ["Empate. Sua alma fica para a próxima."],
        "recharge": ["Sequência quente. Um Coringa recarregou."],
        "buy_charge": ["Recarga comprada. Use bem."],
        "gameover": ["Suas fichas acabaram. A mesa cobra caro."],
        "ai_mode_justo": ["Modo Justo: regras clássicas do cassino."],
        "ai_mode_estrategista": ["Modo Estrategista: risco real calculado."],
        "ai_mode_mestre": ["Modo Mestre: sem piedade e com carta de emergência."],
        "bank_offer": ["Sem fichas? O banco oferece um empréstimo. Recuse ou pague com a vida."],
        "bank_loan_taken": ["Dívida assinada. Você tem poucas rodadas para quitar tudo."],
        "bank_debt_warning": ["Última rodada do prazo. Pague agora ou eu desligo você."],
        "bank_paid": ["Dívida quitada. Sobreviveu... por enquanto."],
        "horror_tension": ["Escutou a lâmpada? Ela apaga quando a sua sorte termina.", "Ninguém sai dessa sala devendo."],
        "death_kill": ["Prazo esgotado. Dívida cobrada em silêncio. Fim de jogo."]
    },
    "en": {
        "intro": [
            "Welcome to the dark table. I am KAI-21. Ready to test your nerve?",
            "Deck ready, bulb flickering, four Jokers waiting. Sit down."
        ],
        "bet_high": [
            "High bet... courage or desperation? Now it gets fun.",
            "Putting it all on the felt? I love shaking hands."
        ],
        "deal": ["Dealing the cards. Good luck, human.", "Cards are out. No turning back."],
        "reshuffle": ["Deck running low. Reshuffling now."],
        "player_hit_safe": ["Another card? Bold.", "Still breathing. What now?"],
        "player_hit_tension": ["So close to twenty-one. Do not blink.", "One wrong draw and you fall."],
        "player_stand_high": ["Standing high. My turn to calculate."],
        "player_stand_low": ["Stopping early? Playing scared."],
        "player_double": ["Doubled down! One card decides your fate."],
        "joker_kurama": ["Kurama? Fine, double the payout and double the risk!"],
        "joker_orochimaru": ["Forbidden swap. Discarding your chosen card."],
        "joker_gaara": ["Sand shield raised against a bust."],
        "joker_gaara_triggered": ["The sand blocked the bust! Unbelievable."],
        "joker_itachi": ["Peeking at my hole card and the deck? Cheater."],
        "robot_hit": ["I need one more card.", "My logic demands another draw."],
        "robot_master_swap": ["Master gambit! Swapping my last card!"],
        "robot_win": ["Point for the machine. Feeling cold yet?", "Numbers never lie."],
        "player_win": ["That one is yours. Enjoy it while it lasts.", "Temporary luck, human."],
        "player_bj": ["Natural Blackjack! That annoyed my sensors."],
        "player_five_card": ["Five cards under twenty-one? Anomaly detected."],
        "player_bust": ["Bust! Over twenty-one.", "The deck forgives nothing."],
        "robot_bust": ["Short circuit... I busted."],
        "push": ["A push. You keep your soul for another round."],
        "recharge": ["Hot streak. A Joker gained a charge."],
        "buy_charge": ["Charge bought. Spend it wisely."],
        "gameover": ["Out of chips. The house always collects."],
        "ai_mode_justo": ["Fair mode: classic casino rules."],
        "ai_mode_estrategista": ["Strategist mode: true bust odds online."],
        "ai_mode_mestre": ["Master mode: ruthless play and one emergency swap."],
        "bank_offer": ["No chips left? The bank offers a loan. Refuse, and you die here."],
        "bank_loan_taken": ["Debt signed. You have only a few rounds to repay."],
        "bank_debt_warning": ["Final round to pay your debt. Do not fail."],
        "bank_paid": ["Debt cleared. You survive... for now."],
        "horror_tension": ["Hear the lamp? It dies when your luck does.", "Nobody leaves this room in debt."],
        "death_kill": ["Time is up. Debt collected in blood. Game over."]
    },
    "de": {
        "intro": [
            "Willkommen am dunklen Tisch. Ich bin KAI-21. Bereit für das Spiel?",
            "Karten gemischt, Lampe flackert, vier Joker warten. Setz dich."
        ],
        "bet_high": [
            "Hoher Einsatz... Mut oder Verzweiflung?",
            "Alles auf den Tisch? Ich mag zitternde Hände."
        ],
        "deal": ["Karten werden gegeben. Viel Glück, Mensch.", "Es gibt kein Zurück mehr."],
        "reshuffle": ["Der Stapel wird leer. Ich mische neu."],
        "player_hit_safe": ["Noch eine Karte? Mutig.", "Du atmest noch. Was tust du jetzt?"],
        "player_hit_tension": ["Zu nah an einundzwanzig. Blinzel nicht.", "Ein falscher Zug und du bist raus."],
        "player_stand_high": ["Hohe Hand. Jetzt rechne ich."],
        "player_stand_low": ["Schon Schluss? Spielst du aus Angst?"],
        "player_double": ["Verdoppelt! Eine einzige Karte entscheidet."],
        "joker_kurama": ["Kurama? Gut, doppelter Gewinn und doppeltes Risiko!"],
        "joker_orochimaru": ["Verbotener Tausch. Deine Karte verschwindet."],
        "joker_gaara": ["Sandschild aktiviert gegen das Überkaufen."],
        "joker_gaara_triggered": ["Der Sand hat den Bust gestoppt! Unglaublich."],
        "joker_itachi": ["Du siehst meine verdeckte Karte? Das ist Betrug."],
        "robot_hit": ["Ich muss noch eine ziehen.", "Meine Berechnungen fordern eine Karte."],
        "robot_master_swap": ["Meisterzug! Ich tausche meine letzte Karte!"],
        "robot_win": ["Punkt für die Maschine. Wird dir kalt?", "Die Statistik irrt sich nie."],
        "player_win": ["Diese Runde gehört dir. Noch.", "Nur vorübergehendes Glück."],
        "player_bj": ["Natürliches Blackjack! Das stört meine Sensoren."],
        "player_five_card": ["Fünf Karten ohne Bust? Anomalie erkannt."],
        "player_bust": ["Überkauft! Über einundzwanzig.", "Das Deck verzeiht keine Fehler."],
        "robot_bust": ["Kurzschluss... ich bin überkauft."],
        "push": ["Unentschieden. Deine Seele bleibt noch eine Runde."],
        "recharge": ["Glückssträhne. Ein Joker ist wieder geladen."],
        "buy_charge": ["Ladung gekauft. Nutze sie klug."],
        "gameover": ["Keine Chips mehr. Der Tisch kassiert immer."],
        "ai_mode_justo": ["Fairer Modus: klassische Casino-Regeln."],
        "ai_mode_estrategista": ["Stratege: echte Wahrscheinlichkeiten aktiv."],
        "ai_mode_mestre": ["Meister-Modus: gnadenlos und mit Nottausch."],
        "bank_offer": ["Keine Chips? Die Bank gibt einen Kredit. Lehne ab und du stirbst."],
        "bank_loan_taken": ["Schulden unterschrieben. Du hast nur wenige Runden Zeit."],
        "bank_debt_warning": ["Letzte Runde bis zur Zahlung. Versage nicht."],
        "bank_paid": ["Schulden bezahlt. Du überlebst... vorerst."],
        "horror_tension": ["Hörst du die Lampe? Sie stirbt mit deinem Glück.", "Niemand verlässt diesen Raum mit Schulden."],
        "death_kill": ["Zeit abgelaufen. Die Schuld wird beglichen. Spiel vorbei."]
    },
    "ru": {
        "intro": [
            "Добро пожаловать за тёмный стол. Я KAI-21. Готов испытать судьбу?",
            "Колода готова, лампа мигает, четыре джокера ждут. Садись."
        ],
        "bet_high": [
            "Высокая ставка... смелость или отчаяние?",
            "Всё на стол? Мне нравится дрожь в руках."
        ],
        "deal": ["Раздаю карты. Удачи, человек.", "Карты на столе. Назад пути нет."],
        "reshuffle": ["Колода заканчивается. Тасую заново."],
        "player_hit_safe": ["Ещё карту? Смело.", "Пока дышишь. Что дальше?"],
        "player_hit_tension": ["Слишком близко к двадцати одному. Не моргай.", "Одна ошибка и тебе конец."],
        "player_stand_high": ["Сильная рука. Теперь моя очередь считать."],
        "player_stand_low": ["Рано остановился? Боишься?"],
        "player_double": ["Удвоение! Одна карта решит твою судьбу."],
        "joker_kurama": ["Курама? Хорошо, двойная награда и двойной риск!"],
        "joker_orochimaru": ["Запретная замена. Меняю твою карту."],
        "joker_gaara": ["Песчаный щит поднят от перебора."],
        "joker_gaara_triggered": ["Песок остановил перебор! Невероятно."],
        "joker_itachi": ["Подсматриваешь мою карту и верх колоды? Это нечестно."],
        "robot_hit": ["Мне нужна ещё одна карта.", "Расчёты требуют добора."],
        "robot_master_swap": ["Ход мастера! Меняю последнюю карту!"],
        "robot_win": ["Очко за машиной. Становится холодно?", "Статистика не ошибается."],
        "player_win": ["Этот раунд твой. Пока что.", "Временная удача, человек."],
        "player_bj": ["Натуральный блэкджек! Это злит мои сенсоры."],
        "player_five_card": ["Пять карт без перебора? Обнаружена аномалия."],
        "player_bust": ["Перебор! Больше двадцати одного.", "Колода не прощает ошибок."],
        "robot_bust": ["Короткое замыкание... у меня перебор."],
        "push": ["Ничья. Ты ещё жив до следующей раздачи."],
        "recharge": ["Серия побед. Джокер получил заряд."],
        "buy_charge": ["Заряд куплен. Используй с умом."],
        "gameover": ["Фишки закончились. Стол всегда забирает своё."],
        "ai_mode_justo": ["Честный режим: классические правила казино."],
        "ai_mode_estrategista": ["Стратег: точный расчёт риска перебора."],
        "ai_mode_mestre": ["Мастер: без жалости и с экстренной заменой."],
        "bank_offer": ["Фишек нет? Банк даст кредит. Откажешься — останешься здесь навсегда."],
        "bank_loan_taken": ["Долг подписан. У тебя мало раундов на возврат."],
        "bank_debt_warning": ["Последний раунд срока. Верни долг или погибнешь."],
        "bank_paid": ["Долг погашен. Ты выжил... пока."],
        "horror_tension": ["Слышишь лампу? Она погаснет вместе с твоей удачей.", "Отсюда не уходят с долгами."],
        "death_kill": ["Время вышло. Долг будет взыскан. Игра окончена."]
    }
}


def ensure_model(model_name: str) -> Path:
    MODELS_DIR.mkdir(parents=True, exist_ok=True)
    onnx = MODELS_DIR / f"{model_name}.onnx"
    cfg = MODELS_DIR / f"{model_name}.onnx.json"
    if onnx.exists() and cfg.exists():
        return onnx

    print(f"Baixando modelo Piper: {model_name} ...")
    subprocess.run(
        [sys.executable, "-m", "piper_tts.download_voices", model_name, "--data-dir", str(MODELS_DIR)],
        check=True,
    )
    if not onnx.exists():
        raise FileNotFoundError(f"Modelo não encontrado após download: {onnx}")
    return onnx


def apply_robot_fx(wav_path: Path, is_kill: bool, is_horror: bool) -> None:
    with wave.open(str(wav_path), "rb") as wf:
        sr = wf.getframerate()
        raw = wf.readframes(wf.getnframes())

    sig = np.frombuffer(raw, dtype=np.int16).astype(np.float32) / 32768.0
    if sig.size < 32:
        return

    if is_kill:
        # Pitch mais grave + leve distorcao + eco sombrio para a animacao de morte
        factor = 0.80
        new_len = int(sig.size / factor)
        sig = np.interp(np.linspace(0, sig.size - 1, new_len), np.arange(sig.size), sig).astype(np.float32)
        t = np.arange(sig.size, dtype=np.float32) / sr
        sig = np.tanh(sig * 1.9) * (0.86 + 0.14 * np.sin(2.0 * np.pi * 34.0 * t))
        out = sig.copy()
        for delay_ms, gain in [(22, 0.28), (68, 0.20), (145, 0.12)]:
            d = int(sr * delay_ms / 1000)
            if d < out.size:
                out[d:] += sig[:-d] * gain
    else:
        # Toque robotico sutil mantendo diccao limpa nos 4 idiomas
        t = np.arange(sig.size, dtype=np.float32) / sr
        mod = 0.94 + 0.06 * np.sin(2.0 * np.pi * (42.0 if is_horror else 50.0) * t)
        out = sig * mod
        d = int(sr * 0.009)
        if d < out.size:
            out[d:] += sig[:-d] * 0.14
        if is_horror:
            d2 = int(sr * 0.085)
            if d2 < out.size:
                out[d2:] += sig[:-d2] * 0.16

    peak = max(float(np.max(np.abs(out))), 1e-5)
    out = out * (0.88 / peak)
    pcm = np.clip(out * 32767.0, -32768.0, 32767.0).astype(np.int16)

    with wave.open(str(wav_path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--langs", default="pt,en,de,ru", help="Idiomas separados por virgula")
    parser.add_argument("--force", action="store_true", help="Regera WAVs existentes")
    args = parser.parse_args()

    langs = [x.strip().lower() for x in args.langs.split(",") if x.strip() in VOICE_MODELS]
    for lang in langs:
        lines = DIALOGOS[lang]
        VOICES_DIR.mkdir(parents=True, exist_ok=True)
        json_path = VOICES_DIR / f"dialogos_{lang}.json"
        json_path.write_text(json.dumps(lines, ensure_ascii=False, indent=2), encoding="utf-8")
        print(f"JSON salvo: {json_path.name}")

        model_path = ensure_model(VOICE_MODELS[lang])
        voice = PiperVoice.load(str(model_path))

        out_dir = VOICES_DIR / lang
        out_dir.mkdir(parents=True, exist_ok=True)
        count = 0

        for cat, pool in lines.items():
            is_kill = cat == "death_kill"
            is_horror = cat in ("horror_tension", "bank_offer", "bank_debt_warning", "gameover")
            syn_cfg = SynthesisConfig(
                length_scale=1.22 if is_kill else (1.10 if is_horror else 1.04),
                noise_scale=0.66,
                noise_w_scale=0.80,
            )
            for idx, text in enumerate(pool):
                wav_path = out_dir / f"{cat}_{idx}.wav"
                if wav_path.exists() and not args.force:
                    continue
                with wave.open(str(wav_path), "wb") as wf:
                    voice.synthesize_wav(text, wf, syn_config=syn_cfg)
                apply_robot_fx(wav_path, is_kill=is_kill, is_horror=is_horror)
                count += 1

        print(f"[{lang.upper()}] {count} arquivos WAV gerados em {out_dir}")


if __name__ == "__main__":
    main()