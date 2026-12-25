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
import barDe from '../bar/i18n/de.json';
import barEn from '../bar/i18n/en.json';
import barFr from '../bar/i18n/fr.json';
import barIt from '../bar/i18n/it.json';
import appearanceDe from '../appearance/i18n/de.json';
import appearanceEn from '../appearance/i18n/en.json';
import appearanceFr from '../appearance/i18n/fr.json';
import appearanceIt from '../appearance/i18n/it.json';
import { mergeCatalogues, TranslationCatalogue } from '../core';
import coreDe from '../core/i18n/de.json';
import coreEn from '../core/i18n/en.json';
import coreFr from '../core/i18n/fr.json';
import coreIt from '../core/i18n/it.json';
import llmDe from '../llm/i18n/de.json';
import authDe from '../auth/i18n/de.json';
import authEn from '../auth/i18n/en.json';
import authFr from '../auth/i18n/fr.json';
import authIt from '../auth/i18n/it.json';
import devicesDe from '../devices/i18n/de.json';
import mcpDe from '../mcp/i18n/de.json';
import llmEn from '../llm/i18n/en.json';
import devicesEn from '../devices/i18n/en.json';
import mcpEn from '../mcp/i18n/en.json';
import llmFr from '../llm/i18n/fr.json';
import devicesFr from '../devices/i18n/fr.json';
import mcpFr from '../mcp/i18n/fr.json';
import llmIt from '../llm/i18n/it.json';
import devicesIt from '../devices/i18n/it.json';
import mcpIt from '../mcp/i18n/it.json';
import mcpClientDe from '../mcp-client/i18n/de.json';
import mcpClientEn from '../mcp-client/i18n/en.json';
import mcpClientFr from '../mcp-client/i18n/fr.json';
import mcpClientIt from '../mcp-client/i18n/it.json';
import speechDe from '../speech/i18n/de.json';
import speechEn from '../speech/i18n/en.json';
import speechFr from '../speech/i18n/fr.json';
import speechIt from '../speech/i18n/it.json';
import themeDe from '../theme/i18n/de.json';
import themeEn from '../theme/i18n/en.json';
import themeFr from '../theme/i18n/fr.json';
import themeIt from '../theme/i18n/it.json';
import frameIt from '../frame/i18n/it.json';
import frameFr from '../frame/i18n/fr.json';
import frameEn from '../frame/i18n/en.json';
import frameDe from '../frame/i18n/de.json';
import appLinkDe from '../app-link/i18n/de.json';
import appLinkEn from '../app-link/i18n/en.json';
import appLinkFr from '../app-link/i18n/fr.json';
import appLinkIt from '../app-link/i18n/it.json';
import reloadDe from '../reload/i18n/de.json';
import reloadEn from '../reload/i18n/en.json';
import reloadFr from '../reload/i18n/fr.json';
import reloadIt from '../reload/i18n/it.json';

export const TEST_APP_NAME = 'TestApp';

export const TEST_APP_CATALOGUES: Readonly<Record<string, TranslationCatalogue>> = {
  de: {
    "ai-settings.intro": "TestApp lässt Mails und, im Modus «Mit KI verdichten», Chat-Nachrichten vom gewählten KI-Anbieter zusammenfassen.",
    "ai-settings.intro-details": "TestApp lässt jede Mail und, bei Slack-, Mastodon-, Telegram-, Hacker-News-, Discourse- und Misskey-Konten im Modus «Mit KI verdichten», jede Chat-Nachricht von einem KI-Modell zusammenfassen. Der gewählte Anbieter erhält dafür den Text deiner Mails und bei diesen Slack-Konten den Text der Chat-Nachricht, bis zu drei frühere Nachrichten desselben Gesprächs (die auch von anderen Leuten sein können), die Anzeigenamen ihrer Absender, den Zeitpunkt der Nachricht und, wo es einen gibt, den Namen des Gesprächs. Bei diesen Mastodon-Konten erhält er den Text des Beitrags (bei einem Beitrag mit Inhaltswarnung nur die Warnzeile), den Anzeigenamen des Absenders, den Zeitpunkt und die Art (Erwähnung, Antwort oder Direktnachricht), aber nie die Adresse des Absenders, den Namen deiner Instanz oder eine Nummer, und keine früheren Nachrichten. Bei diesen Telegram-Konten erhält er den Text der Nachricht, den Anzeigenamen des Absenders, den Zeitpunkt und den Namen des Chats, und als Zusammenhang bei einer Direktnachricht bis zu fünf frühere Nachrichten des Chats (auch deine eigenen) oder bei einer Antwort in einer Gruppe die Nachricht, auf die sie antwortet. Bei diesen Hacker-News-Konten erhält er den Text der Antwort, den Benutzernamen des Absenders, den Zeitpunkt und die Art (Antwort), aber nie eine Nummer, und keine früheren Nachrichten. Bei diesen Discourse-Konten erhält er den Text des Beitrags, den Benutzernamen des Absenders, den Titel des Themas, den Zeitpunkt und die Art (Erwähnung, Antwort oder private Nachricht), aber nie eine Nummer oder die Adresse deines Forums, und keine früheren Nachrichten. Bei diesen Misskey-Konten erhält er den Text der Notiz oder Chatnachricht (mit der Inhaltswarnung, wenn sie eine hat), den Namen des Absenders, den Zeitpunkt und die Art (Erwähnung, Antwort oder Direktnachricht), auch bei Direktnotizen und Chatnachrichten, aber nie eine Nummer oder die Adresse deines Servers, und keine früheren Nachrichten. Slack-, Mastodon-, Telegram-, Hacker-News-, Discourse- und Misskey-Konten im Modus «Nur melden» schicken nichts an den Anbieter.",
    "ai-settings.intro-details-title": "Was an den KI-Anbieter geht",
    "ai-settings.model.empty": "Noch kein Modell eingetragen. Füge eines hinzu oder lass TestApp die Anbieter nach ihren Modellen fragen (Wolken-Symbol „Modelle aktualisieren“), und wähle eines als Standard, damit TestApp Notizen schreiben kann.",
    "ai-settings.model.no-default": "Kein Modell ist als Standard gewählt. Solange das so ist, kann TestApp keine Notizen schreiben.",
    "ai-settings.model.sync-hint": "Der Abgleich fragt bei jedem eingeschalteten Anbieter nach seinen Modellen. Neue Modelle bekommen einen kleinen Testaufruf, der auf das Tagesbudget zählt; besteht er, schaltet TestApp das Modell ein. Er schaltet nur Modelle aus, die er selbst angelegt hat und die der Anbieter nicht mehr nennt, und nur wenn der Anbieter eine vollständige, nicht leere Liste geliefert hat; nie das Standardmodell. Modelle, die du selbst angelegt oder von Hand ein- oder ausgeschaltet hast, fasst er nie mehr an.",
    "ai-settings.provider.discover-search-skipped-budget": "Keine Websuche: Das Tageslimit von 3 Suchen oder das Token-Budget des Tages ist erreicht.",
    "ai-settings.provider.empty": "TestApp kennt noch keinen Anbieter. Leg mit dem Plus-Symbol der Karte einen an, oder starte TestApp neu, dann legt es die Standard-Anbieter an.",
    "ai-settings.provider.privacy": "Ein Anbieter in der Cloud erhält den Text deiner Mails und, bei Slack-Konten im Modus «Mit KI verdichten», die Chat-Nachrichten mit bis zu drei früheren Nachrichten des Gesprächs und den Namen ihrer Absender, bei Mastodon-Konten in diesem Modus den Text des Beitrags (bei einer Inhaltswarnung nur die Warnzeile) mit dem Anzeigenamen des Absenders, bei Telegram-Konten in diesem Modus den Text der Nachricht mit bis zu fünf früheren Nachrichten eines direkten Chats (auch deinen eigenen) oder der Nachricht, auf die eine Antwort antwortet, mit den Namen der Absender, bei Hacker-News-Konten in diesem Modus den Text der Antwort mit dem Benutzernamen des Absenders, bei Discourse-Konten in diesem Modus den Text des Beitrags mit dem Benutzernamen des Absenders und dem Titel des Themas, bei Misskey-Konten in diesem Modus den Text der Notiz oder Chatnachricht (auch einer direkten) mit dem Namen des Absenders, damit er die Notizen schreiben kann; nur ein Anbieter auf deinem eigenen Computer (zum Beispiel Ollama) behält die Texte bei dir.",
    "ai-settings.provider.privacy-title": "Was an die Anbieter geht",
    "ai-settings.readiness.lead": "TestApp kann im Moment keine Notizen schreiben, weil",
    "ai-settings.sync-log.hint": "Eine Zeile je Anbieter und Abgleich, der etwas verändert hat. Hier siehst du die neuesten {{shown}} Zeilen; TestApp behält die neuesten {{kept}}. Der Abgleich schaltet nur Modelle aus, die er selbst angelegt hat.",
    "ai-settings.sync.skipped.budget-exhausted": "Tagesbudget aufgebraucht, nicht getestet",
    "devices.app.client-name": "TestClient",
    "devices.app.scope-explanation": "Ein verbundener TestClient liest deine Daten, soweit sein Zugriff reicht.",
    "mcp-settings.intro": "TestApp lässt ein externes KI-Werkzeug mit deinen Daten arbeiten, soweit dein Zugriff reicht.",
    "mcp-client.app.data-flow": "Die Ergebnisse der verbundenen Werkzeuge gehen über deinen KI-Anbieter, wie alles, was der Assistent von TestApp liest.",
    "mcp-client.app.data-flow-short": "Was eine verbundene App liefert, geht an das Sprachmodell von TestApp.",
    "mcp-client.app.intro": "TestApp lässt seinen Assistenten die Werkzeuge anderer Apps nutzen, die du hier verbindest.",
    "mcp-settings.privacy": "Das Werkzeug und sein Anbieter erhalten die Daten, die es abruft. Du entscheidest, welches Werkzeug du verbindest.",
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
    "ai-settings.intro": "TestApp has mails and, in the mode \"Summarise with AI\", chat messages summarised by the chosen AI provider.",
    "ai-settings.intro-details": "TestApp has an AI model summarise every mail and, for Slack, Mastodon, Telegram, Hacker News, Discourse and Misskey accounts in the mode \"Summarise with AI\", every chat message. For that the chosen provider receives the text of your mails and, for these Slack accounts, the text of the chat message, up to three earlier messages of the same conversation (which can be from other people), the display names of their senders, the time of the message and, where there is one, the name of the conversation. For these Mastodon accounts it receives the text of the post (only the warning line when the post has a content warning), the display name of the sender, the time and the kind (mention, reply or direct message), but never the address of the sender, the name of your instance or any id, and no earlier messages. For these Telegram accounts it receives the text of the message, the display name of the sender, the time and the name of the chat, and as context, for a direct message, up to five earlier messages of the chat (also your own) or, for a reply in a group, the message it answers. For these Hacker News accounts it receives the text of the reply, the user name of its sender, the time and the kind (reply), but never an id, and no earlier messages. For these Discourse accounts it receives the text of the post, the user name of the sender, the title of the topic, the time and the kind (mention, reply or private message), but never an id or the address of your forum, and no earlier messages. For these Misskey accounts it receives the text of the note or chat message (with its content warning, if it has one), the name of the sender, the time and the kind (mention, reply or direct message), also for direct notes and chat messages, but never an id or the address of your server, and no earlier messages. Slack, Mastodon, Telegram, Hacker News, Discourse and Misskey accounts in the mode \"Only notify\" send nothing to the provider.",
    "ai-settings.intro-details-title": "What goes to the AI provider",
    "ai-settings.model.empty": "No model yet. Add one or let TestApp ask the providers for their models (the update icon), and choose one as the default so that TestApp can write notes.",
    "ai-settings.model.no-default": "No model is chosen as the default. As long as that is so, TestApp cannot write notes.",
    "ai-settings.model.sync-hint": "The update asks every enabled provider for its models. A new model gets one small test call that counts against the daily token budget; if it passes, TestApp switches the model on. The update switches off only models that it created itself and that the provider no longer lists, and only when the provider delivered a complete, non-empty list; never the default model. Models that you added or switched on or off by hand are never touched again.",
    "ai-settings.provider.discover-search-skipped-budget": "No web search: the daily limit of 3 searches or the token budget of the day is reached.",
    "ai-settings.provider.empty": "TestApp does not know any provider yet. Add one with the plus icon of the card, or restart TestApp and it adds the standard providers.",
    "ai-settings.provider.privacy": "A provider in the cloud receives the text of your mails and, for Slack accounts in the mode \"Summarise with AI\", the chat messages with up to three earlier messages of the conversation and the names of their senders, for Mastodon accounts in that mode the text of the post (only the warning line when it has a content warning) with the display name of its sender, for Telegram accounts in that mode the text of the message with up to five earlier messages of a direct chat (also your own) or the message a reply answers, with the names of the senders, for Hacker News accounts in that mode the text of the reply with the user name of its sender, for Discourse accounts in that mode the text of the post with the user name of its sender and the title of the topic, for Misskey accounts in that mode the text of the note or chat message (direct ones too) with the name of its sender, so that it can write the notes; only a provider on your own computer (for example Ollama) keeps the texts with you.",
    "ai-settings.provider.privacy-title": "What goes to the providers",
    "ai-settings.readiness.lead": "TestApp cannot write any notes at the moment, because",
    "ai-settings.sync-log.hint": "One row per provider and update that changed something. This list shows the newest {{shown}} rows; TestApp keeps the newest {{kept}}. The update only switches off models that it created itself.",
    "ai-settings.sync.skipped.budget-exhausted": "Daily budget used up, not tested",
    "devices.app.client-name": "TestClient",
    "devices.app.scope-explanation": "A paired TestClient reads your data as far as its access reaches.",
    "mcp-settings.intro": "TestApp lets an external AI tool work with your data as far as your access reaches.",
    "mcp-client.app.data-flow": "The results of the connected tools go through your AI provider, like everything the TestApp assistant reads.",
    "mcp-client.app.data-flow-short": "What a connected app delivers goes to the language model of TestApp.",
    "mcp-client.app.intro": "TestApp lets its assistant use the tools of other apps that you connect here.",
    "mcp-settings.privacy": "The tool and its provider receive the data it fetches. You decide which tool you connect.",
    "mcp-settings.scope-name.read": "Read only",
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
    "ai-settings.intro": "TestApp fait résumer les e-mails et, en mode « Résumer avec l'IA », les messages de chat par le fournisseur d'IA choisi.",
    "ai-settings.intro-details": "TestApp fait résumer chaque e-mail et, pour les comptes Slack, Mastodon, Telegram, Hacker News, Discourse et Misskey en mode « Résumer avec l'IA », chaque message de chat par un modèle d'IA. Le fournisseur choisi reçoit pour cela le texte de vos e-mails et, pour ces comptes Slack, le texte du message de chat, jusqu'à trois messages précédents de la même conversation (qui peuvent venir d'autres personnes), les noms affichés de leurs expéditeurs, l'heure du message et, s'il y en a un, le nom de la conversation. Pour ces comptes Mastodon, il reçoit le texte du message (seulement la ligne d'avertissement si le message a un avertissement de contenu), le nom affiché de l'expéditeur, l'heure et le type (mention, réponse ou message direct), mais jamais l'adresse de l'expéditeur, le nom de votre instance ni aucun identifiant, et aucun message précédent. Pour ces comptes Telegram, il reçoit le texte du message, le nom affiché de l'expéditeur, l'heure et le nom de la discussion, et, comme contexte, pour un message direct, jusqu'à cinq messages précédents de la discussion (aussi les vôtres) ou, pour une réponse dans un groupe, le message auquel elle répond. Pour ces comptes Hacker News, il reçoit le texte de la réponse, le nom d'utilisateur de l'expéditeur, l'heure et le type (réponse), mais jamais d'identifiant, et aucun message précédent. Pour ces comptes Discourse, il reçoit le texte du message, le nom d'utilisateur de l'expéditeur, le titre du sujet, l'heure et le type (mention, réponse ou message privé), mais jamais d'identifiant ni l'adresse de votre forum, et aucun message précédent. Pour ces comptes Misskey, il reçoit le texte de la note ou du message de chat (avec son avertissement de contenu, s'il en a un), le nom de l'expéditeur, l'heure et le type (mention, réponse ou message direct), aussi pour les notes directes et les messages de chat, mais jamais d'identifiant ni l'adresse de votre serveur, et aucun message précédent. Les comptes Slack, Mastodon, Telegram, Hacker News, Discourse et Misskey en mode « Seulement signaler » n'envoient rien au fournisseur.",
    "ai-settings.intro-details-title": "Ce qui est envoyé au fournisseur d'IA",
    "ai-settings.model.empty": "Aucun modèle enregistré. Ajoutez-en un ou laissez TestApp demander leurs modèles aux fournisseurs (icône de mise à jour), puis choisissez-en un par défaut pour que TestApp puisse rédiger des notes.",
    "ai-settings.model.no-default": "Aucun modèle n'est choisi par défaut. Tant que c'est le cas, TestApp ne peut pas rédiger de notes.",
    "ai-settings.model.sync-hint": "La mise à jour demande à chaque fournisseur activé la liste de ses modèles. Un nouveau modèle reçoit un petit appel de test, qui compte dans le budget quotidien de jetons ; s'il réussit, TestApp active le modèle. Elle ne désactive que les modèles qu'elle a créés elle-même et que le fournisseur ne liste plus, et seulement lorsque le fournisseur a livré une liste complète et non vide ; jamais le modèle par défaut. Les modèles que vous avez ajoutés vous-même ou activés ou désactivés à la main ne sont plus jamais modifiés.",
    "ai-settings.provider.discover-search-skipped-budget": "Pas de recherche web : la limite quotidienne de 3 recherches ou le budget de jetons du jour est atteint.",
    "ai-settings.provider.empty": "TestApp ne connaît encore aucun fournisseur. Ajoutez-en un avec l'icône plus de la carte, ou redémarrez TestApp, il crée alors les fournisseurs standard.",
    "ai-settings.provider.privacy": "Un fournisseur dans le cloud reçoit le texte de vos e-mails et, pour les comptes Slack en mode « Résumer avec l'IA », les messages de chat avec jusqu'à trois messages précédents de la conversation et les noms de leurs expéditeurs, pour les comptes Mastodon dans ce mode le texte du message (seulement la ligne d'avertissement en cas d'avertissement de contenu) avec le nom affiché de son expéditeur, pour les comptes Telegram dans ce mode le texte du message avec jusqu'à cinq messages précédents d'une discussion directe (aussi les vôtres) ou le message auquel répond la réponse, avec les noms des expéditeurs, pour les comptes Hacker News dans ce mode le texte de la réponse avec le nom d'utilisateur de son expéditeur, pour les comptes Discourse dans ce mode le texte du message avec le nom d'utilisateur de son expéditeur et le titre du sujet, pour les comptes Misskey dans ce mode le texte de la note ou du message de chat (directs compris) avec le nom de son expéditeur, pour pouvoir rédiger les notes ; seul un fournisseur sur votre propre ordinateur (par exemple Ollama) garde les textes chez vous.",
    "ai-settings.provider.privacy-title": "Ce qui est envoyé aux fournisseurs",
    "ai-settings.readiness.lead": "TestApp ne peut pas rédiger de notes pour le moment, car",
    "ai-settings.sync-log.hint": "Une ligne par fournisseur et par mise à jour qui a changé quelque chose. Cette liste montre les {{shown}} lignes les plus récentes ; TestApp conserve les {{kept}} plus récentes. La mise à jour ne désactive que les modèles qu'elle a créés elle-même.",
    "ai-settings.sync.skipped.budget-exhausted": "Budget quotidien épuisé, pas de test",
    "devices.app.client-name": "TestClient",
    "devices.app.scope-explanation": "Un TestClient associé lit vos données dans la limite de son accès.",
    "mcp-settings.intro": "TestApp laisse un outil d’IA externe travailler avec vos données dans la limite de votre accès.",
    "mcp-client.app.data-flow": "Les résultats des outils connectés passent par votre fournisseur d’IA, comme tout ce que lit l’assistant de TestApp.",
    "mcp-client.app.data-flow-short": "Ce qu’une application connectée fournit est transmis au modèle de langage de TestApp.",
    "mcp-client.app.intro": "TestApp permet à son assistant d’utiliser les outils d’autres apps que vous connectez ici.",
    "mcp-settings.privacy": "L’outil et son fournisseur reçoivent les données qu’il récupère. Vous décidez quel outil vous connectez.",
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
    "ai-settings.intro": "TestApp fa riassumere le e-mail e, nella modalità «Riassumere con l'IA», i messaggi di chat dal fornitore di IA scelto.",
    "ai-settings.intro-details": "TestApp fa riassumere da un modello di IA ogni mail e, per gli account Slack, Mastodon, Telegram, Hacker News, Discourse e Misskey nella modalità «Riassumere con l'IA», ogni messaggio di chat. Il fornitore scelto riceve per questo il testo delle tue mail e, per questi account Slack, il testo del messaggio di chat, fino a tre messaggi precedenti della stessa conversazione (che possono essere di altre persone), i nomi visualizzati dei loro mittenti, l'ora del messaggio e, se c'è, il nome della conversazione. Per questi account Mastodon riceve il testo del post (solo la riga di avviso se il post ha un avviso sul contenuto), il nome visualizzato del mittente, l'ora e il tipo (menzione, risposta o messaggio diretto), ma mai l'indirizzo del mittente, il nome della tua istanza o un numero di identificazione, e nessun messaggio precedente. Per questi account Telegram riceve il testo del messaggio, il nome visualizzato del mittente, l'ora e il nome della chat e, come contesto, per un messaggio diretto fino a cinque messaggi precedenti della chat (anche i tuoi) o, per una risposta in un gruppo, il messaggio a cui risponde. Per questi account Hacker News riceve il testo della risposta, il nome utente del mittente, l'ora e il tipo (risposta), ma mai un numero di identificazione, e nessun messaggio precedente. Per questi account Discourse riceve il testo del post, il nome utente del mittente, il titolo dell'argomento, l'ora e il tipo (menzione, risposta o messaggio privato), ma mai un numero di identificazione o l'indirizzo del tuo forum, e nessun messaggio precedente. Per questi account Misskey riceve il testo della nota o del messaggio di chat (con l'avviso sul contenuto, se ne ha uno), il nome del mittente, l'ora e il tipo (menzione, risposta o messaggio diretto), anche per le note dirette e i messaggi di chat, ma mai un numero di identificazione o l'indirizzo del tuo server, e nessun messaggio precedente. Gli account Slack, Mastodon, Telegram, Hacker News, Discourse e Misskey nella modalità «Solo segnalare» non inviano nulla al fornitore.",
    "ai-settings.intro-details-title": "Cosa arriva al fornitore di IA",
    "ai-settings.model.empty": "Ancora nessun modello. Aggiungine uno o lascia che TestApp chieda ai fornitori i loro modelli (icona di aggiornamento), e scegline uno come predefinito, così TestApp può scrivere note.",
    "ai-settings.model.no-default": "Nessun modello è scelto come predefinito. Finché è così, TestApp non può scrivere note.",
    "ai-settings.model.sync-hint": "L'aggiornamento chiede a ogni fornitore abilitato l'elenco dei suoi modelli. Un nuovo modello riceve una piccola chiamata di prova, che conta nel budget giornaliero di token; se la supera, TestApp abilita il modello. Disabilita solo i modelli che ha creato da sé e che il fornitore non elenca più, e solo se il fornitore ha consegnato un elenco completo e non vuoto; mai il modello predefinito. I modelli che hai aggiunto tu o che hai abilitato o disabilitato a mano non vengono più modificati.",
    "ai-settings.provider.discover-search-skipped-budget": "Nessuna ricerca web: è stato raggiunto il limite giornaliero di 3 ricerche o il budget di token del giorno.",
    "ai-settings.provider.empty": "TestApp non conosce ancora nessun fornitore. Aggiungine uno con l'icona più della scheda, oppure riavvia TestApp: creerà i fornitori standard.",
    "ai-settings.provider.privacy": "Un fornitore nel cloud riceve il testo delle tue mail e, per gli account Slack nella modalità «Riassumere con l'IA», i messaggi di chat con fino a tre messaggi precedenti della conversazione e i nomi dei loro mittenti, per gli account Mastodon in questa modalità il testo del post (solo la riga di avviso se ha un avviso sul contenuto) con il nome visualizzato del mittente, per gli account Telegram in questa modalità il testo del messaggio con fino a cinque messaggi precedenti di una chat diretta (anche i tuoi) o il messaggio a cui risponde la risposta, con i nomi dei mittenti, per gli account Hacker News in questa modalità il testo della risposta con il nome utente del suo mittente, per gli account Discourse in questa modalità il testo del post con il nome utente del suo mittente e il titolo dell'argomento, per gli account Misskey in questa modalità il testo della nota o del messaggio di chat (anche diretti) con il nome del suo mittente, per poter scrivere le note; solo un fornitore sul tuo computer (per esempio Ollama) tiene i testi presso di te.",
    "ai-settings.provider.privacy-title": "Cosa arriva ai fornitori",
    "ai-settings.readiness.lead": "Al momento TestApp non può scrivere note, perché",
    "ai-settings.sync-log.hint": "Una riga per fornitore e per aggiornamento che ha cambiato qualcosa. Questo elenco mostra le {{shown}} righe più recenti; TestApp conserva le {{kept}} più recenti. L'aggiornamento disabilita solo i modelli che ha creato da sé.",
    "ai-settings.sync.skipped.budget-exhausted": "Budget giornaliero esaurito, non testato",
    "devices.app.client-name": "TestClient",
    "devices.app.scope-explanation": "Un TestClient collegato legge i tuoi dati nei limiti del suo accesso.",
    "mcp-settings.intro": "TestApp lascia che uno strumento di IA esterno lavori con i tuoi dati nei limiti del tuo accesso.",
    "mcp-client.app.data-flow": "I risultati degli strumenti collegati passano dal tuo fornitore di IA, come tutto ciò che legge l’assistente di TestApp.",
    "mcp-client.app.data-flow-short": "Ciò che un’app collegata fornisce va al modello linguistico di TestApp.",
    "mcp-client.app.intro": "TestApp permette al suo assistente di usare gli strumenti di altre app che colleghi qui.",
    "mcp-settings.privacy": "Lo strumento e il suo fornitore ricevono i dati che richiama. Decidi tu quale strumento collegare.",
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
  de: [coreDe, themeDe, frameDe, appearanceDe, speechDe, llmDe, mcpDe, authDe, devicesDe, mcpClientDe, barDe, appLinkDe, reloadDe],
  en: [coreEn, themeEn, frameEn, appearanceEn, speechEn, llmEn, mcpEn, authEn, devicesEn, mcpClientEn, barEn, appLinkEn, reloadEn],
  fr: [coreFr, themeFr, frameFr, appearanceFr, speechFr, llmFr, mcpFr, authFr, devicesFr, mcpClientFr, barFr, appLinkFr, reloadFr],
  it: [coreIt, themeIt, frameIt, appearanceIt, speechIt, llmIt, mcpIt, authIt, devicesIt, mcpClientIt, barIt, appLinkIt, reloadIt],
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
