<p align="center"><img src="logo.png" alt="Premios" width="360"></p>

# Premios — plugin de Jellyfin

Muestra los **premios y nominaciones** de cada película o serie en su ficha, enlazados a la colección de su
categoría, y marca la ganadora con una banda **«GANADORA»** solo dentro de la colección de esa categoría.

- Jellyfin **12.4** (.NET 10).
- Jellyfin web (y las apps que la usan por dentro) mediante [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation):
  sin tocar ningún fichero del servidor.
- API JSON para otros clientes (p. ej. un fork de Wholphin).

## Instalación

1. En Jellyfin: **Panel de control → Plugins → Repositorios → +** y añade
   `https://raw.githubusercontent.com/Harrenkyym/jellyfin-plugin-premios/main/manifest.json`
2. Si no lo tienes, añade también el repositorio de File Transformation
   (`https://www.iamparadox.dev/jellyfin/plugins/manifest.json`) e instala **File Transformation**.
3. En el **Catálogo**, instala **Premios** y reinicia Jellyfin.

## De dónde salen los datos

La única fuente es el `.nfo` de cada elemento (el de la película o `tvshow.nfo`). El plugin lee este bloque, que
Jellyfin conserva pero ignora:

```xml
<premios>
  <premio nombre="Óscar" edicion="2024" categoria="Mejor película" resultado="ganadora"
          carpeta="Óscar/Óscar 2024/Mejor película"/>
  <premio nombre="Óscar" edicion="2024" categoria="Mejor actriz de reparto" resultado="nominada"
          carpeta="Óscar/Óscar 2024/Mejor actriz de reparto"/>
</premios>
```

- `resultado`: `ganadora` o `nominada`.
- `carpeta`: ruta de la colección de la categoría dentro de la biblioteca de premios (por defecto, la biblioteca
  llamada **Premios**). La carpeta padre es la edición y la de arriba, el premio. El plugin la resuelve a la
  colección o carpeta de Jellyfin para enlazarla.

Los `.nfo` se leen bajo demanda y se guardan en memoria mientras no cambien (fecha y tamaño). Un `.nfo` mal formado
no rompe nada: se intenta leer solo el bloque `<premios>`.

## Qué se ve en Jellyfin web

- **Ficha** de película o serie: bloque propio *Premios y nominaciones* después del reparto, una línea por
  premio y edición, al estilo de FilmAffinity (`1961  Óscar: 5 premios: Mejor película, Mejor dirección… 10
  nominaciones`). Se nombran los premios ganados y de las nominaciones solo se da el número (total de
  candidaturas). El nombre del premio lleva a la carpeta de esa edición y cada categoría ganada, a su
  colección. Primero los grandes premios (Óscar, Globos de Oro, BAFTA, César, Goya…); con más de seis líneas,
  el resto queda tras «Ver todos».
- **Colección de una categoría** (dentro de la biblioteca de premios): la ganadora lleva una banda diagonal
  «GANADORA» en la esquina del póster. No aparece en ningún otro sitio (otras bibliotecas, Inicio, búsquedas,
  ni en el póster de la propia colección).

Todo se puede desactivar o retitular en **Panel de control → Plugins → Premios**.

## API

Todas las rutas de datos exigen el token de Jellyfin del usuario (`Authorization: MediaBrowser Token="…"`) y solo
devuelven lo que ese usuario puede ver. Con una clave de API del servidor (Panel de control → Claves de API) se ve todo. Los ids van como los de Jellyfin (32 caracteres hexadecimales, sin guiones). Los campos van en PascalCase, como en el resto de la API de Jellyfin, y los nulos se omiten.

### `GET /Premios/Items/{itemId}`

```json
{
  "ItemId": "…",
  "Premios": [
    { "Nombre": "Óscar", "Edicion": "2024", "Categoria": "Mejor película", "Resultado": "ganadora",
      "Ganadora": true, "Carpeta": "Óscar/Óscar 2024/Mejor película",
      "ColeccionId": "…", "EdicionId": "…", "PremioId": "…" }
  ],
  "EsCategoria": false,
  "Carpeta": null,
  "Ganadoras": []
}
```

Si `itemId` es una colección de categoría de la biblioteca de premios, `EsCategoria` es `true` y `Ganadoras` trae
los ids de sus ganadoras.

### `GET /Premios/Colecciones/{coleccionId}/Ganadoras`

`{ "ColeccionId": "…", "Carpeta": "Óscar/Óscar 2024/Mejor película", "Ganadoras": ["…"] }`

### `GET /Premios/Config`

Opciones de presentación (`MostrarBloqueFicha`, `TituloBloque`, `MostrarBanda`, `TextoBanda`, `Version`) para que
otros clientes se comporten igual que la web.

## Desarrollo

```sh
dotnet test Jellyfin.Plugin.Premios.sln
```

Publicar una versión: crear y subir una etiqueta anotada `vX.Y.Z` (su mensaje es el registro de cambios).
GitHub Actions compila, prueba, crea la release con el `.zip` y añade la versión a `manifest.json`.

## Licencia

GPL-3.0, como Jellyfin.
