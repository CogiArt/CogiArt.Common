// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Word lists of the role recognition, grouped by function, German, English, French and Italian together.
 * Every entry is lower case without accents and with "ss" for sharp s; a phrase is words separated by one space, apostrophes and hyphens count as spaces.
 */
const list = (words: string): ReadonlySet<string> => new Set(words.split(' '));
const phrases = (...entries: string[]): readonly (readonly string[])[] => entries.map((entry) => entry.split(' '));

export const KC_ROLE_ABBREVIATIONS = list('dr mr mrs ms prof bzw ca nr st mme mlle sig dott ing hr fr vs etc ecc ggf evtl');

export const KC_ROLE_YES_NO = list('yes yeah no nope ok okay sure ja nein jawohl oui non si');

export const KC_ROLE_REPLY_WORDS = list(
  'yes yeah no nope ok okay sure thanks thank you please not like that this it the one first second third last shorter longer friendlier more less ' +
    'ja nein jawohl danke bitte genau gut passt nicht so das es die der den erste ersten zweite zweiten dritte dritten letzte letzten kurzer langer freundlicher mehr weniger ' +
    'oui non merci d accord pas comme ca le la premier premiere deuxieme second seconde troisieme dernier derniere plus moins court long ' +
    'si grazie va bene non cosi il lo prima primo seconda secondo terza terzo ultima ultimo piu meno corto lungo ' +
    'very much sehr vielen dank beaucoup mille tante molto confirm cancel confirme annule conferma annulla bestatige',
);

export const KC_ROLE_SALUTATIONS = phrases(
  'sehr geehrte', 'sehr geehrter', 'sehr geehrtes', 'liebe', 'lieber', 'liebes', 'dear', 'to whom', 'madame', 'monsieur', 'mesdames', 'messieurs',
  'chere', 'cher', 'gentile', 'gentili', 'egregio', 'egregia', 'spettabile', 'caro', 'cara', 'cari',
);

export const KC_ROLE_GREETINGS = phrases(
  'guten tag', 'guten morgen', 'guten abend', 'good morning', 'good afternoon', 'good evening', 'hallo', 'hoi', 'gruezi', 'salu', 'hi', 'hey', 'hello', 'bonjour', 'bonsoir', 'salut', 'coucou', 'ciao', 'buongiorno', 'buonasera', 'salve',
);

export const KC_ROLE_TITLES = list('frau herr herrn familie mr mrs ms miss sir madam madame monsieur mme signor signora signore dottor dottoressa');

export const KC_ROLE_REQUESTS = phrases(
  'can you', 'could you', 'would you', 'will you', 'i want to', 'i would like to', 'i d like to',
  'kannst du', 'konntest du', 'wurdest du', 'ich mochte', 'ich will', 'ich wurde gerne',
  'peux tu', 'pouvez vous', 'pourrais tu', 'pourriez vous', 'je veux', 'je voudrais', 'j aimerais',
  'puoi', 'potresti', 'puo', 'potrebbe', 'vorrei', 'voglio',
  'i need to', 'i have to', 'ich muss', 'je dois', 'devo',
);

export const KC_ROLE_FILLERS = phrases(
  'please', 'kindly', 'just', 'so', 'also', 'then', 'now', 'bitte', 'mal', 'dann', 'auch', 'und', 'jetzt',
  's il te plait', 's il vous plait', 'stp', 'svp', 'et', 'puis', 'ensuite', 'aussi', 'maintenant',
  'per favore', 'per piacere', 'poi', 'e', 'anche', 'ora', 'inoltre', 'and',
);

export const KC_ROLE_JOINERS = list('and then und dann danach ausserdem et puis ensuite e poi inoltre');

export const KC_ROLE_CONTENT_MARKERS = list('that dass que qu che');

export const KC_ROLE_REMINDER_INFINITIVES = list('erinnern rappeler ricordare');

export const KC_ROLE_REMINDERS = phrases(
  'remind me', 'erinnere mich', 'erinner mich', 'mich erinnern', 'rappelle moi', 'rappelez moi', 'me rappeler', 'fais moi penser', 'ricordami', 'ricordarmi',
);

export const KC_ROLE_MEMORY_OPENINGS = phrases(
  'remember', 'note that', 'keep in mind', 'from now on', 'whenever', 'every time',
  'merk dir', 'merke dir', 'behalte', 'vergiss nicht', 'ab jetzt', 'ab sofort', 'kunftig', 'in zukunft', 'immer wenn', 'jedes mal wenn',
  'retiens', 'retenez', 'souviens toi', 'n oublie pas', 'desormais', 'dorenavant', 'a partir de maintenant', 'chaque fois',
  'make sure', 'don t forget', 'do not forget', 'set a reminder', 'note down', 'denk daran', 'denk dran', 'sorg dafur', 'halte fest',
  'pense a', 'fais en sorte', 'note que', 'assicurati', 'mettimi un promemoria', 'segna che',
  'ricorda', 'ricordati', 'tieni presente', 'non dimenticare', 'd ora in poi', 'd ora in avanti', 'ogni volta',
);

export const KC_ROLE_WRITE_VERBS = list(
  'write draft compose reply answer respond formulate ' +
    'schreib schreibe verfasse verfass formuliere formulier antworte beantworte entwirf entwerfe ' +
    'ecris ecrivez redige redigez reponds repondez formule ' +
    'scrivi scrivigli scrivile rispondi rispondigli rispondile redigi componi ' +
    'entschuldige bedank bedanke gratuliere lade frag excuse demande scusati chiedi',
);

export const KC_ROLE_SPEECH_ACT_VERBS = list(
  'apologise apologize decline thank invite congratulate ask inform confirm cancel bestatige kundige informiere ' +
    'remercie felicite confirme annule informe ringrazia invita conferma annulla disdici informa',
);

export const KC_ROLE_NOUN_PREPOSITIONS = list('of from von vom de d del dell della di');

export const KC_ROLE_REVISION_WORDS = list('shorter longer friendlier kurzer langer freundlicher court corto lungo');

export const KC_ROLE_WRITE_MESSAGE_VERBS = list('mail email message maile');

export const KC_ROLE_MAKE_VERBS = list('prepare send create make erstelle erstell mach mache schick schicke sende bereite prepare preparez envoie envoyez fais prepara manda invia crea fammi');

export const KC_ROLE_DOCUMENT_NOUNS = list('letter email mail message reply note response confirmation invitation brief schreiben nachricht antwort zusage absage einladung bestatigung lettre courrier reponse lettera messaggio risposta conferma invito');

export const KC_ROLE_SEARCH_VERBS = list(
  'find search show look list read check summarise summarize ' +
    'finde such suche zeig zeige lies pruf prufe fasse fass ' +
    'cherche cherchez trouve trouvez montre montrez lis resume resumez retrouve verifie affiche ' +
    'cerca trova mostra mostrami leggi riassumi riassumimi controlla elenca ' +
    'open offne ouvre apri regarde guarda verifica dimmi count zahle compte conta',
);

export const KC_ROLE_WRITE_INFINITIVES = list(
  'write draft compose reply answer respond email mail apologise apologize decline thank invite congratulate inform confirm cancel ' +
    'schreiben verfassen formulieren antworten beantworten absagen zusagen kundigen gratulieren einladen ' +
    'ecrire rediger repondre formuler annuler remercier feliciter inviter confirmer ' +
    'scrivere rispondere redigere disdire annullare ringraziare invitare confermare',
);

export const KC_ROLE_SEARCH_INFINITIVES = list(
  'find search show look list read check summarise summarize suchen finden zeigen lesen prufen zusammenfassen chercher trouver retrouver montrer lire resumer verifier cercare trovare mostrare leggere riassumere controllare',
);

export const KC_ROLE_TELL_VERBS = list('tell sag sage dis dites digli dille let');

export const KC_ROLE_SPEAKER_WORDS = list('me us mir uns moi nous');

export const KC_ROLE_SEARCH_OPENINGS = phrases(
  'i am looking for', 'i m looking for', 'ich suche', 'je cherche', 'je recherche', 'sto cercando', 'cerco',
);

export const KC_ROLE_NEED_OPENINGS = phrases('i need', 'ich brauche', 'il me faut', 'j ai besoin d', 'j ai besoin de', 'mi serve', 'mi occorre', 'ho bisogno di');

export const KC_ROLE_INDEFINITE_ARTICLES = list('a an ein eine einen un une una uno');

export const KC_ROLE_DEFINITE_ARTICLES = list('the die der das den le la l il lo gli');

export const KC_ROLE_ADDRESSEE_PREPOSITIONS = list('to an a au alla al');

export const KC_ROLE_CALENDAR_VERBS = list('add put trag trage ajoute ajoutez inscris metti aggiungi segna');

export const KC_ROLE_ASK_ME_OPENINGS = phrases(
  'give me', 'i wonder', 'do you know', 'gib mir', 'nenn mir', 'weisst du', 'ich frage mich', 'donne moi', 'tu sais', 'je me demande', 'dammi', 'sai', 'mi chiedo',
);

export const KC_ROLE_PREPOSITIONS = list('at since until from by with um bis seit von mit ab depuis jusqu da fino per con');

export const KC_ROLE_QUESTION_OPENINGS = phrases(
  'what', 'who', 'whom', 'whose', 'when', 'where', 'why', 'how', 'which', 'did', 'does', 'do', 'is', 'are', 'was', 'were', 'has', 'have', 'any', 'am i',
  'wie', 'wer', 'wen', 'wem', 'wann', 'wo', 'wohin', 'woher', 'warum', 'wieso', 'weshalb', 'welche', 'welcher', 'welches', 'welchen', 'gibt', 'hat', 'habe', 'hast', 'haben', 'ist', 'sind', 'war', 'waren',
  'quand', 'qui', 'que', 'qu', 'quoi', 'ou', 'comment', 'pourquoi', 'combien', 'quel', 'quelle', 'quels', 'quelles', 'est ce', 'y a', 'as tu', 'avez vous', 'ai je',
  'chi', 'cosa', 'che', 'quando', 'dove', 'perche', 'come', 'quanto', 'quanti', 'quale', 'quali', 'c e', 'ci sono',
);

export const KC_ROLE_LETTER_OPENINGS = phrases(
  'thank you for', 'thanks for your', 'as discussed', 'i am writing', 'further to',
  'vielen dank fur', 'danke fur dein', 'danke fur deine', 'danke fur ihre', 'wie besprochen', 'bezugnehmend',
  'merci pour', 'comme convenu', 'suite a', 'je vous ecris',
  'grazie per', 'come concordato', 'facendo seguito', 'le scrivo',
);
