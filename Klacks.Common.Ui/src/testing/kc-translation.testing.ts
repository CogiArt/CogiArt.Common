// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Translations for specs: the library's language files merged like kcTranslateLoader does, plus a stand-in app catalogue with
 * the texts every app must bring, returned at once (no import, no HTTP) so a spec can switch the language and read texts
 * synchronously. English for a language without a file.
 */
import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { Observable, of } from 'rxjs';
import appearanceDe from '../appearance/i18n/de.json';
import appearanceEn from '../appearance/i18n/en.json';
import appearanceFr from '../appearance/i18n/fr.json';
import appearanceIt from '../appearance/i18n/it.json';
import { mergeCatalogues, TranslationCatalogue } from '../core';
import coreDe from '../core/i18n/de.json';
import coreEn from '../core/i18n/en.json';
import coreFr from '../core/i18n/fr.json';
import coreIt from '../core/i18n/it.json';
import speechDe from '../speech/i18n/de.json';
import speechEn from '../speech/i18n/en.json';
import speechFr from '../speech/i18n/fr.json';
import speechIt from '../speech/i18n/it.json';
import themeDe from '../theme/i18n/de.json';
import themeEn from '../theme/i18n/en.json';
import themeFr from '../theme/i18n/fr.json';
import themeIt from '../theme/i18n/it.json';

export const TEST_APP_NAME = 'TestApp';

export const TEST_APP_CATALOGUES: Readonly<Record<string, TranslationCatalogue>> = {
  de: {
    "profile.settings.language-hint": "Hinweis der App zur Sprache.",
    "settings.speech.cleanup.not-configured": "Kein lokaler Glätt-Dienst eingerichtet. Die Adresse wird in der Server-Konfiguration hinterlegt (TestApp:Speech:CleanupUrl).",
    "settings.speech.glossary.intro": "TestApp schreibt Namen nach der Spracherkennung richtig: Was hier als Verhörer steht, wird durch den Namen ersetzt, nur als ganzes Wort. Die Liste bleibt auf diesem Server; nur mit der KI-Korrektur gehen die Namen der Liste zusammen mit dem erkannten Text an dein Standardmodell.",
    "settings.speech.glossary.mishearings-hint": "Mehrere mit Komma trennen, zum Beispiel: Klaxi, Klacksi",
    "settings.speech.microphone.hint": "TestApp speichert die Aufnahme nicht. Die Aufnahme geht an TestApp und weiter an dein Klacks.Stt, oder an den Cloud-Anbieter, wenn du ein Cloud-Modell gewählt hast.",
    "settings.speech.privacy": "TestApp schickt eine Aufnahme nur an Klacks.Stt auf diesem Computer, ausser du wählst unter «Modell» einen Cloud-Anbieter: Dann geht sie an ihn. Das Startskript von TestApp startet Klacks.Stt und sagt TestApp, wo es läuft: Du trägst keine Adresse und keinen Schlüssel ein. Klacks.Stt gehört nicht zu TestApp und muss einmal separat installiert werden. Änderungen speichern sich sofort.",
    "settings.speech.voice-privacy": "Der Assistent kann seine Antworten vorlesen. Der Text geht nur an Klacks.Stt auf diesem Computer, nie an den KI-Anbieter und nie an einen Cloud-Dienst. Das Audio wird nicht gespeichert.",
    "settings.speech.voice-replies-hint": "Standardmässig an. Vorgelesen wird erst, wenn die Stimme bereit ist, und nur neue Antworten, nie der Verlauf. Der vorgelesene Text geht an Klacks.Stt auf diesem Computer.",
    "settings.speech.voice-unreachable": "Die Sprachausgabe auf diesem Computer läuft nicht. Starte TestApp mit seinem Startskript, das startet sie mit.",
    "speech.status.unreachable": "Die Spracherkennung auf diesem Computer läuft nicht. Starte TestApp mit seinem Startskript, das startet sie mit.",
    "speech.voice-error.voice-not-installed": "Die Stimme ist noch nicht installiert. TestApp lädt die Sprachmodelle beim Start automatisch.",
  },
  en: {
    "profile.settings.language-hint": "The app hint about the language.",
    "settings.speech.cleanup.not-configured": "No local smoothing service is set up. Its address is entered in the server configuration (TestApp:Speech:CleanupUrl).",
    "settings.speech.glossary.intro": "TestApp writes names correctly after the speech recognition: what is listed here as a mishearing is replaced by the name, only as a whole word. The list stays on this server; only with the AI correction do the names of the list go to your default model together with the recognised text.",
    "settings.speech.glossary.mishearings-hint": "Separate several with commas, for example: Klaxi, Klacksi",
    "settings.speech.microphone.hint": "TestApp does not store the recording. It goes to TestApp and on to your Klacks.Stt, or to the cloud provider when you chose a cloud model.",
    "settings.speech.privacy": "TestApp sends a recording only to Klacks.Stt on this computer, unless you choose a cloud provider under «Model»: then it goes there. The TestApp start script starts Klacks.Stt and tells TestApp where it runs: you never enter an address or a key. Klacks.Stt is not part of TestApp and has to be installed once separately. Changes are saved at once.",
    "settings.speech.voice-privacy": "The assistant can read its answers aloud. The text goes only to Klacks.Stt on this computer, never to the AI provider and never to a cloud service. The audio is not stored.",
    "settings.speech.voice-replies-hint": "On by default. Answers are read only once the voice is ready, and only new answers, never the history. The text that is read goes to Klacks.Stt on this computer.",
    "settings.speech.voice-unreachable": "Speech output on this computer is not running. Start TestApp with its start script, which starts it too.",
    "speech.status.unreachable": "Speech recognition on this computer is not running. Start TestApp with its start script, which starts it too.",
    "speech.voice-error.voice-not-installed": "The voice is not installed yet. TestApp loads the speech models automatically at the start.",
  },
  fr: {
    "profile.settings.language-hint": "L'indication de l'app sur la langue.",
    "settings.speech.cleanup.not-configured": "Aucun service de lissage local n'est configuré. Son adresse se règle dans la configuration du serveur (TestApp:Speech:CleanupUrl).",
    "settings.speech.glossary.intro": "TestApp écrit correctement les noms après la reconnaissance vocale : ce qui figure ici comme erreur d'écoute est remplacé par le nom, uniquement en tant que mot entier. La liste reste sur ce serveur ; seulement avec la correction par l’IA, les noms de la liste partent vers votre modèle par défaut avec le texte reconnu.",
    "settings.speech.glossary.mishearings-hint": "Séparez-en plusieurs par des virgules, par exemple : Klaxi, Klacksi",
    "settings.speech.microphone.hint": "TestApp ne conserve pas l'enregistrement. Il va à TestApp, puis à votre Klacks.Stt, ou au fournisseur cloud si vous avez choisi un modèle cloud.",
    "settings.speech.privacy": "TestApp n'envoie un enregistrement qu'à Klacks.Stt sur cet ordinateur, sauf si vous choisissez un fournisseur cloud sous « Modèle » : il lui est alors envoyé. Le script de démarrage de TestApp démarre Klacks.Stt et indique à TestApp où il tourne : vous ne saisissez ni adresse ni clé. Klacks.Stt ne fait pas partie de TestApp et doit être installé une fois séparément. Les modifications sont enregistrées aussitôt.",
    "settings.speech.voice-privacy": "L'assistant peut lire ses réponses à voix haute. Le texte va uniquement à Klacks.Stt sur cet ordinateur, jamais au fournisseur d'IA ni à un service cloud. L'audio n'est pas enregistré.",
    "settings.speech.voice-replies-hint": "Activé par défaut. La lecture ne commence que lorsque la voix est prête, et seulement pour les nouvelles réponses, jamais pour l'historique. Le texte lu est envoyé à Klacks.Stt sur cet ordinateur.",
    "settings.speech.voice-unreachable": "La sortie vocale ne tourne pas sur cet ordinateur. Démarrez TestApp avec son script de démarrage, qui la démarre aussi.",
    "speech.status.unreachable": "La reconnaissance vocale ne tourne pas sur cet ordinateur. Démarrez TestApp avec son script de démarrage, qui la démarre aussi.",
    "speech.voice-error.voice-not-installed": "La voix n’est pas encore installée. TestApp charge les modèles vocaux automatiquement au démarrage.",
  },
  it: {
    "profile.settings.language-hint": "L'indicazione dell'app sulla lingua.",
    "settings.speech.cleanup.not-configured": "Nessun servizio di levigatura locale configurato. Il suo indirizzo si imposta nella configurazione del server (TestApp:Speech:CleanupUrl).",
    "settings.speech.glossary.intro": "TestApp scrive correttamente i nomi dopo il riconoscimento vocale: ciò che è indicato qui come errore di ascolto viene sostituito dal nome, solo come parola intera. La lista resta su questo server; solo con la correzione IA i nomi della lista vanno al tuo modello predefinito insieme al testo riconosciuto.",
    "settings.speech.glossary.mishearings-hint": "Separane più di uno con virgole, ad esempio: Klaxi, Klacksi",
    "settings.speech.microphone.hint": "TestApp non salva la registrazione. Va a TestApp e poi al tuo Klacks.Stt, o al fornitore cloud se hai scelto un modello cloud.",
    "settings.speech.privacy": "TestApp invia una registrazione solo a Klacks.Stt su questo computer, a meno che tu non scelga un fornitore cloud in «Modello»: allora va a lui. Lo script di avvio di TestApp avvia Klacks.Stt e dice a TestApp dove gira: non inserisci né indirizzo né chiave. Klacks.Stt non fa parte di TestApp e va installato una volta separatamente. Le modifiche si salvano subito.",
    "settings.speech.voice-privacy": "L'assistente può leggere le sue risposte ad alta voce. Il testo va solo a Klacks.Stt su questo computer, mai al fornitore di IA né a un servizio cloud. L'audio non viene salvato.",
    "settings.speech.voice-replies-hint": "Attivo per impostazione predefinita. La lettura parte solo quando la voce è pronta, e solo per le nuove risposte, mai per la cronologia. Il testo letto viene inviato a Klacks.Stt su questo computer.",
    "settings.speech.voice-unreachable": "La sintesi vocale su questo computer non è in funzione. Avvia TestApp con il suo script di avvio, che la avvia insieme.",
    "speech.status.unreachable": "Il riconoscimento vocale su questo computer non è in funzione. Avvia TestApp con il suo script di avvio, che lo avvia insieme.",
    "speech.voice-error.voice-not-installed": "La voce non è ancora installata. TestApp carica i modelli vocali automaticamente all’avvio.",
  },
};

const LIBRARY: Readonly<Record<string, readonly TranslationCatalogue[]>> = {
  de: [coreDe, themeDe, appearanceDe, speechDe],
  en: [coreEn, themeEn, appearanceEn, speechEn],
  fr: [coreFr, themeFr, appearanceFr, speechFr],
  it: [coreIt, themeIt, appearanceIt, speechIt],
};

export class KcBundledTranslateLoader implements TranslateLoader {
  getTranslation(lang: string): Observable<TranslationCatalogue> {
    const language = lang in LIBRARY ? lang : 'en';
    return of(mergeCatalogues(LIBRARY[language], TEST_APP_CATALOGUES[language], TEST_APP_NAME));
  }
}

export const kcTestTranslation = () =>
  importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: KcBundledTranslateLoader } }));

export const useEnglish = (): void => {
  TestBed.inject(TranslateService).use('en');
};
