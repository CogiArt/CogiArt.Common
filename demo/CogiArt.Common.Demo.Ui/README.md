# CogiArt.Common Demo UI

Angular demo of the library `CogiArt.Common.Ui` (`npm start`, `npm test`, `npm run lint`, `npm run build`).

## Bar gallery: the screenshot gate

Gate before a bar is reported done: run this and look at the PNGs.

```
npm run bar-gallery
npm run bar-gallery -- --out <folder> --skip-build
```

The command builds the demo (`ng build`), serves `dist/demo` from a tiny static server on a free port inside its own process, opens the page `/?page=bar-gallery`
with a headless Edge (Chrome, or the browser in `EDGE_PATH`, also work) and stops the server at the end. The page renders the real `kc-bar` in all three roles
(listen, write, conduct), stacked, with every button, dummy text, a multiline bar with its field focused, one switchable role icon and the field reset an app sets;
`&theme=dark`, `&hint=1` (locked microphone, hint popover open) and `&narrow=1` (420px bar) select the variants. Output, default
`artifacts/bar-gallery` (git-ignored; never commit the PNGs): `bar-gallery-light.png`, `bar-gallery-dark.png`, `bar-gallery-hint-light.png`,
`bar-gallery-hint-dark.png`, `bar-gallery-narrow-light.png`, `bar-gallery-narrow-dark.png`. The script prints the folder and exits non-zero if the build, the browser or a picture fails.

## Frame gallery: screenshots of the app frame

```
npm run frame-gallery
npm run frame-gallery -- --out <folder> --skip-build
```

Photographs the page `/?page=frame` (the real `kc-app-frame` with neutral sample texts; `theme=dark|warm`, `role=write|conduct` select the variants, `parts=on` shows the own header parts of an app, with `panel=open` the bell panel, `problem=on` the problem state of the bell) light and
dark, wide (1200px) and narrow (420px, inside an iframe so the media queries apply). Output, default `artifacts/frame-gallery` (git-ignored).

## Sections gallery: screenshots of the section outline

```
npm run sections-gallery -- --out <folder>
```

Photographs `/?page=sections` (`kc-app-sections` with a stand-in shell; `variant=rows|silent|plain`, `view=profile` for the profile page, `theme=dark|warm`) light and dark, wide (1200px) and narrow (420px). Default output `artifacts/sections-gallery` (git-ignored).

## Walk through the sign-in at the house

```
npm run house-way-walk [-- --skip-build]
```

Serves the built demo twice (app and house, two origins) with invented server answers, drives a headless Edge or Chrome of its own
through the way there and back, refusal, expiry, the second tab of a proof, Back and reload, and writes the pictures into
`artifacts/house-way-walk` (git-ignored). `/allow` in the demo is only a stand-in of the house's page.

With the real server, once the demo API and the demo UI are built (`dotnet build ../CogiArt.Common.Demo.Api`, `npm run build`):

```
npm run house-way-real-walk
```

It starts two demo APIs as house and app with databases of its own, which it drops again, pairs them on the command line and
walks through signing in, two finishes at once, cancelling, an unreachable house, a sensitive step that opens only with the
proof at the house (and one refused there), an emergency link and an emergency code. It needs the PostgreSQL
of the demo's settings and `psql` (or `PSQL` naming it).
