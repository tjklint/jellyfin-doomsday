<div align="center">

# DOOMSDAY

**Franchise watch orders for Jellyfin: the MCU, Star Wars, Star Trek, Middle-earth, X-Men and more as road maps, with playlists in any order.**

[Browse the watch orders](https://tjklint.com/jellyfin-doomsday/)

<img src="docs/media/demo.gif" alt="Scrolling the Doomsday map: hero, countdown, Phase One chapter, posters along the road" width="720">

![Jellyfin 12.4+](https://img.shields.io/badge/Jellyfin-12.4%2B-00a4dc?style=for-the-badge&logo=jellyfin&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10-512bd4?style=for-the-badge&logo=dotnet&logoColor=white)
![Svelte 5](https://img.shields.io/badge/Svelte-5-ff3e00?style=for-the-badge&logo=svelte&logoColor=white)
[![Total downloads](https://img.shields.io/github/downloads/tjklint/jellyfin-doomsday/total?style=for-the-badge&logo=github&label=Total%20downloads)](https://github.com/tjklint/jellyfin-doomsday/releases)
[![Sponsor](https://img.shields.io/badge/Sponsor-tjklint-ea4aaa?style=for-the-badge&logo=githubsponsors&logoColor=white)](https://github.com/sponsors/tjklint)

</div>

## What you get

- **Road maps** for 17 franchises: the MCU, the DCEU, Star Wars, Star Trek, Middle-earth, X-Men, Jurassic Park, The Conjuring and more from the community.
- **Real watch orders:** release, story order, and fan favourites like the *Machete order* and *Road to Doomsday*.
- **Your progress** from Jellyfin's watch history, and you can mark titles you saw elsewhere.
- **Character debuts** for every chapter.
- **Playlists and collections** in route order, with their own covers.
- **Requests through Seerr** for what you're missing, if your admin connects it.
- **Your own order:** drag, skip and add titles.
- **A countdown** to *Avengers: Doomsday*.

<img src="docs/media/picker.jpg" alt="The franchise picker: franchises on shelves, each with its emblem and how much of it is in the library" width="560">

<table>
  <tr>
    <td width="66%"><img src="docs/media/chapter.jpg" alt="Phase One chapter with character debuts and the road of posters"></td>
    <td rowspan="2"><img src="docs/media/mobile.jpg" alt="The map on a phone"></td>
  </tr>
  <tr>
    <td><img src="docs/media/finale.jpg" alt="The Avengers: Doomsday finale, with Doctor Doom on his throne"></td>
  </tr>
</table>

No studio artwork ships with the plugin: posters come from your library or your server's TMDB provider. Emblems are from [game-icons.net](https://game-icons.net) ([credits](web/public/emblems/CREDITS.md)).

## Install

Needs **Jellyfin 12.4+**. In *Dashboard → Plugins → Repositories*, add:

```
https://raw.githubusercontent.com/tjklint/jellyfin-doomsday/gh-pages/manifest.json
```

Install **Doomsday** from the catalog and restart.

## Use

Open `https://<your-jellyfin>/Doomsday/`. For a header button, install [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation); add [Plugin Pages](https://github.com/IAmParadox27/jellyfin-plugin-pages) to open the map inside Jellyfin.

<img src="docs/media/inapp.jpg" alt="The map open inside Jellyfin, with the Doomsday button in the header" width="720">

Admins can hide franchises or give one its own header button.

<img src="docs/media/franchise-buttons.jpg" alt="Doomsday, Star Trek and Star Wars buttons in Jellyfin's header" width="480">

<img src="docs/media/starwars.jpg" alt="Star Wars open inside Jellyfin from its header button, with the release, chronological and Machete order routes" width="720">

Save any route as a playlist (plays in order in every app) or a collection (some apps re-sort these).

<img src="docs/media/covers.jpg" alt="Doomsday's route covers on Jellyfin's Collections and Playlists pages" width="720">

<img src="docs/media/franchise-covers.jpg" alt="Collection covers for Star Wars, Middle-earth, Star Trek and X-Men routes" width="720">

## Develop

Node 22+, Docker, and the .NET 10 SDK (or Docker).

```bash
cd web && npm ci && npm run build && cd ..   # builds the map into the plugin
dotnet build -c Release && dotnet test -c Release
dev/up.sh                                    # Jellyfin 12.4 on :8097 with placeholder media, login dev/dev
```

`cd web && npm run dev` reloads the UI live. Franchises live in [`packs/`](packs/).

## Contributing

New franchises are one JSON file; see [CONTRIBUTING.md](CONTRIBUTING.md).

## Sponsors

[Sponsor me on GitHub](https://github.com/sponsors/tjklint) if Doomsday made your rewatch better. ❤️

## License

[GPL-3.0](LICENSE)
