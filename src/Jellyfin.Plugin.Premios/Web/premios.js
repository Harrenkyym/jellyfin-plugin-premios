/*
 * Plugin «Premios» para Jellyfin web.
 * - Ficha de película/serie: bloque propio «Premios y nominaciones» después del reparto, una línea por
 *   premio y edición (estilo FilmAffinity): premios ganados por nombre y nominaciones como número.
 *   La línea enlaza a la edición en la biblioteca Premios; cada categoría ganada, a su colección.
 * - Colección de una edición de la biblioteca Premios («Óscar 2025»): barra para filtrar por categoría,
 *   banda «GANADORA» en las que ganaron algo (o la categoría elegida) y, bajo cada póster, sus categorías.
 *   Desde la ficha, una categoría ganada abre la edición ya filtrada (?premiosCategoria=).
 * - Colección de categoría de la biblioteca Premios (formato antiguo): banda «GANADORA» en el póster de la ganadora.
 *   Solo ahí: ni en otras bibliotecas, ni en Inicio, ni en búsquedas, ni en el póster de la colección.
 * Sin dependencias. Si la API del plugin falla, la página queda exactamente como sin el plugin.
 */
(function () {
    'use strict';

    if (window.__premiosPlugin) {
        return;
    }
    window.__premiosPlugin = true;

    var CACHE_MS = 60 * 1000;
    var cache = new Map();
    var config = null;
    var observador = null;
    var turno = 0;

    function cliente() {
        if (window.ApiClient) {
            return window.ApiClient;
        }
        var sc = window.ServerConnections;
        return sc && typeof sc.currentApiClient === 'function' ? sc.currentApiClient() : null;
    }

    function getJSON(ruta) {
        var c = cliente();
        if (!c) {
            return Promise.reject(new Error('Sin ApiClient'));
        }
        return c.getJSON(c.getUrl(ruta));
    }

    function normId(id) {
        return String(id || '').replace(/-/g, '').toLowerCase();
    }

    function parametros() {
        var h = window.location.hash || '';
        var q = h.indexOf('?') >= 0 ? h.slice(h.indexOf('?') + 1) : (window.location.search || '').replace(/^\?/, '');
        return new URLSearchParams(q);
    }

    function idDeRuta() {
        var ruta = (window.location.hash || '') + ' ' + window.location.pathname;
        if (!/details/i.test(ruta)) {
            return null;
        }
        var id = parametros().get('id');
        return id ? normId(id) : null;
    }

    function paginaVisible() {
        var paginas = document.querySelectorAll('.itemDetailPage');
        for (var i = 0; i < paginas.length; i++) {
            if (!paginas[i].classList.contains('hide')) {
                return paginas[i];
            }
        }
        return null;
    }

    function cargarConfig() {
        if (config) {
            return Promise.resolve(config);
        }
        return getJSON('Premios/Config').then(function (c) {
            config = c;
            return c;
        });
    }

    function datosDe(id) {
        var e = cache.get(id);
        if (e && Date.now() - e.t < CACHE_MS) {
            return e.p;
        }
        var p = getJSON('Premios/Items/' + id);
        cache.set(id, { t: Date.now(), p: p });
        p.catch(function () {
            cache.delete(id);
        });
        return p;
    }

    // Colección (categoría) → su ficha; carpeta (premio o edición) → su listado, como al navegar la biblioteca.
    function enlace(id, esCarpeta) {
        var c = cliente();
        var servidor = parametros().get('serverId') || (c && typeof c.serverId === 'function' ? c.serverId() : '');
        var ruta = esCarpeta ? '#/list?parentId=' : '#/details?id=';
        return ruta + normId(id) + (servidor ? '&serverId=' + encodeURIComponent(servidor) : '');
    }

    function el(etiqueta, clase, texto) {
        var n = document.createElement(etiqueta);
        if (clase) {
            n.className = clase;
        }
        if (texto != null) {
            n.textContent = texto;
        }
        return n;
    }

    // Destino de una categoría: la vista de su premio y año, ya filtrada por esa categoría.
    function hrefCategoria(p) {
        return p.Nombre && p.Edicion ? hrefVista(p.Nombre, p.Edicion, p.Categoria) : null;
    }

    // Destino de la línea de un premio y edición: la vista de ese premio y año.
    function hrefEdicion(p) {
        return p.Nombre && p.Edicion ? hrefVista(p.Nombre, p.Edicion) : null;
    }

    function enlaceOTexto(href, clase, texto) {
        var n;
        if (href) {
            n = el('a', clase, texto);
            n.href = href;
        } else {
            n = el('span', clase, texto);
        }
        return n;
    }

    /* ---------- Ficha: bloque de premios ---------- */

    // Orden de los premios en la ficha, como en FilmAffinity: los grandes primero; el resto, en el orden del .nfo.
    var ORDEN = ['Óscar', 'Globos de Oro', 'BAFTA', 'César', 'Goya', 'Premios del Cine Europeo',
        'Festival de Cannes', 'Festival de Venecia', 'Berlinale', 'Festival de San Sebastián'];
    var LINEAS_VISIBLES = 6;

    function rango(nombre) {
        var i = ORDEN.indexOf(nombre);
        return i < 0 ? ORDEN.length : i;
    }

    // Una entrada por premio y edición: { nombre, edicion, enlace, ganadas: [...], total }.
    function agrupar(premios) {
        var grupos = [];
        var porClave = new Map();
        premios.forEach(function (p, i) {
            var clave = p.Nombre + '\u0000' + p.Edicion;
            var g = porClave.get(clave);
            if (!g) {
                g = { nombre: p.Nombre, edicion: p.Edicion, enlace: hrefEdicion(p), persona: 'Obra' in p,
                    ganadas: [], nominadas: [], listas: [], pos: i };
                porClave.set(clave, g);
                grupos.push(g);
            }
            (p.EsLista ? g.listas : p.Ganadora ? g.ganadas : g.nominadas).push(p);
        });
        grupos.sort(function (a, b) {
            return (rango(a.nombre) - rango(b.nombre))
                || (a.nombre === b.nombre ? String(a.edicion).localeCompare(String(b.edicion)) : 0)
                || (a.pos - b.pos);
        });
        return grupos;
    }

    function plural(n, uno, varios) {
        return n + ' ' + (n === 1 ? uno : varios);
    }

    // «1961  Óscar: 5 premios: Mejor película, Mejor dirección… 10 nominaciones»
    // La línea lleva a la edición del premio; cada categoría ganada, a su colección.
    // «Lista: Mejores películas de la historia» → «Mejores películas de la historia» (ya se sabe que es una lista).
    function sinLista(cat) {
        return String(cat).replace(/^s*Lista:s*/i, '');
    }

    // Categoría (con enlace) y, si es de una persona, la obra entre paréntesis (con enlace a su ficha).
    function etiqueta(cuerpo, p) {
        cuerpo.appendChild(enlaceOTexto(hrefCategoria(p), 'premios-categoria', sinLista(p.Categoria)));
        if (p.Interpretes && p.Interpretes.length) {
            cuerpo.appendChild(document.createTextNode(' (' + p.Interpretes.join(', ') + ')'));
        }
        if (p.Obra) {
            cuerpo.appendChild(document.createTextNode(' ('));
            cuerpo.appendChild(enlaceOTexto(p.ObraId ? enlace(p.ObraId, false) : null, 'premios-obra', p.Obra));
            cuerpo.appendChild(document.createTextNode(')'));
        }
    }

    function pintarLinea(g) {
        var fila = el('div', 'premios-linea' + (g.ganadas.length ? ' premios-linea--ganadora' : ''));
        fila.appendChild(el('span', 'premios-anio', g.edicion));

        var cuerpo = el('span', 'premios-texto');
        cuerpo.appendChild(enlaceOTexto(g.enlace, 'premios-nombre', g.nombre));
        var total = g.ganadas.length + g.nominadas.length;

        if (g.ganadas.length) {
            cuerpo.appendChild(document.createTextNode(
                g.ganadas.length > 1 ? ': ' + plural(g.ganadas.length, 'premio', 'premios') + ': ' : ': '));
            g.ganadas.forEach(function (p, i) {
                if (i) {
                    cuerpo.appendChild(document.createTextNode(', '));
                }
                etiqueta(cuerpo, p);
            });
            if (total > g.ganadas.length) {
                cuerpo.appendChild(document.createTextNode('. '));
                cuerpo.appendChild(el('span', 'premios-nominaciones', plural(total, 'nominación', 'nominaciones')));
            }
        } else if (total === 0) {
            // Solo listas (p. ej. las 10 películas del año del AFI): ni ganadora ni nominada.
            cuerpo.appendChild(document.createTextNode(': '));
        } else if (total === 1) {
            cuerpo.appendChild(document.createTextNode(g.persona ? ': nominación a ' : ': nominada a '));
            etiqueta(cuerpo, g.nominadas[0]);
        } else {
            cuerpo.appendChild(document.createTextNode(': '));
            cuerpo.appendChild(el('span', 'premios-nominaciones', plural(total, 'nominación', 'nominaciones')));
            var obras = g.nominadas.map(function (p) { return p.Obra; }).filter(function (o, i, a) { return o && a.indexOf(o) === i; });
            if (g.persona && obras.length === 1) {
                cuerpo.appendChild(document.createTextNode(' (' + obras[0] + ')'));
            }
        }
        g.listas.forEach(function (p, i) {
            if (i || total) {
                cuerpo.appendChild(document.createTextNode(total && !i ? '. En la lista: ' : ', '));
            }
            etiqueta(cuerpo, p);
        });
        cuerpo.title = g.ganadas.concat(g.nominadas).map(function (p) {
            return (p.Ganadora ? '🏆 ' : '· ') + p.Categoria + (p.Obra ? ' (' + p.Obra + ')' : '');
        }).concat(g.listas.map(function (p) { return '· ' + p.Categoria + ' (lista)'; })).join('\n');
        fila.appendChild(cuerpo);
        return fila;
    }

    function pintarBloque(pagina, id, datos) {
        var seccion = el('div', 'verticalSection detailVerticalSection premios-seccion');
        seccion.setAttribute('data-premios-item', id);

        var ganadas = datos.Premios.filter(function (p) { return p.Ganadora; }).length;
        var listas = datos.Premios.filter(function (p) { return p.EsLista; }).length;
        var candidaturas = datos.Premios.length - listas;
        var resumen = [];
        if (candidaturas) {
            resumen.push(plural(ganadas, 'premio', 'premios'), plural(candidaturas, 'nominación', 'nominaciones'));
        }
        if (listas) {
            resumen.push(plural(listas, 'lista', 'listas'));
        }
        var titulo = el('h2', 'sectionTitle sectionTitle-cards padded-right premios-titulo', config.TituloBloque);
        titulo.appendChild(el('span', 'premios-resumen', resumen.join(' · ')));
        seccion.appendChild(titulo);

        var lista = el('div', 'premios-lista padded-right');
        var grupos = agrupar(datos.Premios);
        grupos.forEach(function (g, i) {
            var linea = pintarLinea(g);
            if (i >= LINEAS_VISIBLES) {
                linea.classList.add('premios-oculta');
            }
            lista.appendChild(linea);
        });
        seccion.appendChild(lista);

        if (grupos.length > LINEAS_VISIBLES) {
            var mas = el('button', 'premios-mas', 'Ver todos (' + grupos.length + ')');
            mas.type = 'button';
            mas.addEventListener('click', function () {
                lista.querySelectorAll('.premios-oculta').forEach(function (n) { n.classList.remove('premios-oculta'); });
                mas.remove();
            });
            seccion.appendChild(mas);
        }

        // Persona: antes de su filmografía.
        var filmografia = datos.persona ? pagina.querySelector('.collectionItems') : null;
        if (filmografia && filmografia.parentNode) {
            filmografia.parentNode.insertBefore(seccion, filmografia);
            return true;
        }

        // Después del reparto; si la ficha no tiene reparto, antes de colecciones/recomendaciones.
        var reparto = pagina.querySelector('#castCollapsible');
        var siguiente = pagina.querySelector('#collectionsCollapsible, #similarCollapsible');
        if (reparto && reparto.parentNode) {
            reparto.parentNode.insertBefore(seccion, reparto.nextSibling);
        } else if (siguiente && siguiente.parentNode) {
            siguiente.parentNode.insertBefore(seccion, siguiente);
        } else {
            var sec = pagina.querySelector('.detailPageSecondaryContainer');
            if (!sec) {
                return false;
            }
            sec.appendChild(seccion);
        }
        return true;
    }

    /* ---------- Colección de categoría: banda GANADORA ---------- */

    var CONTENEDORES_HIJOS = '.collectionItems, #childrenCollapsible, #listChildrenCollapsible';

    function ponerBandas(pagina, ganadoras) {
        pagina.querySelectorAll(CONTENEDORES_HIJOS).forEach(function (cont) {
            cont.querySelectorAll('.card[data-id]').forEach(function (card) {
                if (!ganadoras.has(normId(card.getAttribute('data-id')))) {
                    return;
                }
                var destino = card.querySelector('.cardScalable') || card.querySelector('.cardImageContainer');
                if (!destino || destino.querySelector('.premios-banda')) {
                    return;
                }
                var banda = el('div', 'premios-banda');
                banda.setAttribute('aria-label', config.TextoBanda);
                banda.appendChild(el('span', null, config.TextoBanda));
                destino.appendChild(banda);
            });
        });
    }

    function vigilarBandas(pagina, ganadoras) {
        ponerBandas(pagina, ganadoras);
        var pendiente = false;
        observador = new MutationObserver(function () {
            if (pendiente) {
                return;
            }
            pendiente = true;
            window.requestAnimationFrame(function () {
                pendiente = false;
                ponerBandas(pagina, ganadoras);
            });
        });
        observador.observe(pagina, { childList: true, subtree: true });
    }

    /* ---------- Colección de una edición: cinta, categorías bajo cada póster y barra de filtro ---------- */

    // Filtro elegido en cada edición durante la sesión (para no perderlo al volver atrás).
    var filtros = new Map();

    function corto(cat) {
        var s = sinLista(cat).replace(/^Mejor(es)?\s+/i, '');
        return s.charAt(0).toUpperCase() + s.slice(1);
    }

    function ponerBanda(card, poner) {
        var destino = card.querySelector('.cardScalable') || card.querySelector('.cardImageContainer');
        if (!destino) {
            return;
        }
        var banda = destino.querySelector('.premios-banda');
        if (poner && !banda) {
            banda = el('div', 'premios-banda');
            banda.setAttribute('aria-label', config.TextoBanda);
            banda.appendChild(el('span', null, config.TextoBanda));
            destino.appendChild(banda);
        } else if (!poner && banda) {
            banda.remove();
        }
    }

    function ganoEn(info, cat) {
        return !!info && info.Categorias.some(function (c) { return c.Ganadora && c.Categoria === cat; });
    }

    function tieneCat(info, cat) {
        return !!info && info.Categorias.some(function (c) { return c.Categoria === cat; });
    }

    function pintarCategorias(card, info, cat) {
        var clave = (cat || '') + '\u0000' + (info ? info.Categorias.length : 0);
        var lista = card.querySelector('.premios-cats');
        if (lista && lista.getAttribute('data-clave') === clave) {
            return;
        }
        if (lista) {
            lista.remove();
        }
        if (!info || !info.Categorias.length) {
            return;
        }
        var caja = card.querySelector('.cardBox') || card;
        lista = el('div', 'premios-cats');
        lista.setAttribute('data-clave', clave);
        info.Categorias.forEach(function (c, i) {
            var clase = c.EsLista ? 'premios-cat--lista' : (c.Ganadora ? 'premios-cat--ganada' : 'premios-cat--nominada');
            var quien = c.Interpretes && c.Interpretes.length ? ' (' + c.Interpretes.join(', ') + ')' : '';
            var n = el('span', 'premios-cat ' + clase + (c.Categoria === cat ? ' premios-cat--sel' : ''),
                (c.Ganadora ? '★ ' : '') + corto(c.Categoria) + quien);
            n.title = c.Categoria + quien + (c.EsLista ? ': en la lista' : (c.Ganadora ? ': ganadora' : ': nominada'));
            lista.appendChild(n);
            if (i < info.Categorias.length - 1) {
                lista.appendChild(document.createTextNode(' · '));
            }
        });
        caja.appendChild(lista);
    }

    function pintarBarra(pagina, ed) {
        // El primer contenedor con tarjetas (hay otros vacíos y ocultos en la parte de arriba de la ficha).
        var cont = Array.prototype.find.call(pagina.querySelectorAll(CONTENEDORES_HIJOS), function (c) {
            return !c.classList.contains('hide') && c.querySelector('.card[data-id]');
        });
        if (!cont || !cont.parentNode) {
            return false;
        }
        var cuenta = new Map();
        ed.datos.Elementos.forEach(function (e) {
            e.Categorias.forEach(function (c) {
                cuenta.set(c.Categoria, (cuenta.get(c.Categoria) || 0) + 1);
            });
        });

        var barra = el('div', 'premios-barra padded-left padded-right');
        barra.setAttribute('data-premios-item', ed.id);
        var fila = el('div', 'premios-chips');
        fila.setAttribute('role', 'toolbar');
        fila.setAttribute('aria-label', 'Filtrar por categoría');
        [null].concat(ed.datos.Categorias).forEach(function (cat) {
            var b = el('button', 'premios-chip', cat ? corto(cat) : 'Todas');
            b.type = 'button';
            if (cat) {
                b.title = cat;
            }
            b.appendChild(el('span', 'premios-chip-n', String(cat ? (cuenta.get(cat) || 0) : ed.datos.Elementos.length)));
            b.addEventListener('click', function () {
                ed.cat = cat;
                filtros.set(ed.id, { cat: ed.cat, solo: ed.solo });
                aplicarEdicion(pagina, ed);
            });
            b.premiosCat = cat;
            fila.appendChild(b);
        });

        var pie = el('div', 'premios-barra-pie');
        ed.resumen = el('p', 'premios-filtro-resumen');
        ed.resumen.setAttribute('aria-live', 'polite');
        var solo = el('button', 'premios-chip premios-solo', 'Solo ganadoras');
        solo.type = 'button';
        solo.addEventListener('click', function () {
            ed.solo = !ed.solo;
            filtros.set(ed.id, { cat: ed.cat, solo: ed.solo });
            aplicarEdicion(pagina, ed);
        });
        ed.hayGanadoras = ed.datos.Elementos.some(function (e) { return e.Ganadas > 0; });
        pie.appendChild(ed.resumen);
        if (ed.hayGanadoras) {
            pie.appendChild(solo);
        }

        barra.appendChild(fila);
        barra.appendChild(pie);
        cont.parentNode.insertBefore(barra, cont);
        ed.barra = barra;
        ed.botonSolo = solo;
        return true;
    }

    function aplicarEdicion(pagina, ed) {
        if (!ed.barra || !ed.barra.isConnected) {
            if (!pintarBarra(pagina, ed)) {
                return;
            }
        }
        var cat = ed.cat;
        ed.barra.querySelectorAll('.premios-chips .premios-chip').forEach(function (b) {
            b.setAttribute('aria-pressed', String(b.premiosCat === cat));
        });
        ed.botonSolo.setAttribute('aria-pressed', String(ed.solo));

        var vistas = 0;
        var ganadoras = 0;
        pagina.querySelectorAll(CONTENEDORES_HIJOS).forEach(function (cont) {
            var cards = Array.prototype.slice.call(cont.querySelectorAll('.card[data-id]'));
            cards.forEach(function (card) {
                var info = ed.porItem.get(normId(card.getAttribute('data-id')));
                var gano = cat ? ganoEn(info, cat) : !!info && info.Ganadas > 0;
                var dentro = cat ? tieneCat(info, cat) : true;
                var visible = dentro && (!ed.solo || gano);
                card.classList.toggle('premios-fuera', !visible);
                if (visible) {
                    vistas++;
                    if (gano) {
                        ganadoras++;
                    }
                }
                if (config.MostrarBanda) {
                    ponerBanda(card, gano);
                }
                pintarCategorias(card, info, cat);
            });

            // Orden: con filtro, la ganadora de esa categoría primero; después, el de la API
            // (más premios ganados, después más candidaturas). Solo se mueve algo si el orden cambia.
            var porPadre = new Map();
            cards.forEach(function (card) {
                var p = card.parentNode;
                if (!porPadre.has(p)) {
                    porPadre.set(p, []);
                }
                porPadre.get(p).push(card);
            });
            porPadre.forEach(function (lista, padre) {
                var clave = function (card) {
                    var id = normId(card.getAttribute('data-id'));
                    var pos = ed.posicion.has(id) ? ed.posicion.get(id) : 1e6;
                    return (cat && ganoEn(ed.porItem.get(id), cat) ? 0 : 1e7) + pos;
                };
                var ordenadas = lista.slice().sort(function (a, b) { return clave(a) - clave(b); });
                if (ordenadas.some(function (c, i) { return c !== lista[i]; })) {
                    ordenadas.forEach(function (c) { padre.appendChild(c); });
                }
            });
        });

        var texto;
        var esLista = cat ? ed.datos.Elementos.some(function (e) {
            return e.Categorias.some(function (c) { return c.Categoria === cat && c.EsLista; });
        }) : !ed.hayGanadoras;
        if (esLista) {
            texto = (cat ? corto(cat) + ': ' : '') + plural(vistas, 'título', 'títulos') + ' en la lista';
        } else if (cat) {
            texto = corto(cat) + ': ' + plural(vistas, 'título', 'títulos')
                + (ganadoras ? (ed.solo ? '' : ', la ganadora primero') : ', ninguna ganadora en la videoteca');
        } else {
            texto = ed.solo
                ? plural(vistas, 'título', 'títulos') + ' con algún premio'
                : 'Todas las categorías: primero los que más premios ganaron, después las nominadas';
        }
        if (ed.resumen.textContent !== texto) {
            ed.resumen.textContent = texto;
        }
    }

    function vigilarEdicion(pagina, id, datos) {
        var previo = filtros.get(id) || {};
        var inicial = parametros().get('premiosCategoria');
        var ed = {
            id: id,
            datos: datos,
            porItem: new Map(),
            posicion: new Map(),
            cat: inicial && datos.Categorias.indexOf(inicial) >= 0 ? inicial : (previo.cat || null),
            solo: !!previo.solo,
            barra: null
        };
        datos.Elementos.forEach(function (e, i) {
            ed.porItem.set(normId(e.ItemId), e);
            ed.posicion.set(normId(e.ItemId), i);
        });
        filtros.set(id, { cat: ed.cat, solo: ed.solo });

        aplicarEdicion(pagina, ed);
        var pendiente = false;
        observador = new MutationObserver(function () {
            if (pendiente) {
                return;
            }
            pendiente = true;
            window.requestAnimationFrame(function () {
                pendiente = false;
                aplicarEdicion(pagina, ed);
            });
        });
        observador.observe(pagina, { childList: true, subtree: true });
    }

    /* ---------- Vista de premios (sin colecciones): Premios › Premio › Año ---------- */
    // Ruta: #/home?premios=1[&premio=Óscar[&edicion=2024]][&categoria=…][&resultado=ganadora|todas]
    // Se pinta encima de Inicio (que Jellyfin siempre sabe mostrar) y desaparece al salir de esa ruta.

    function hrefVista(premio, edicion, categoria, resultado) {
        var p = ['premios=1'];
        if (premio) {
            p.push('premio=' + encodeURIComponent(premio));
        }
        if (edicion) {
            p.push('edicion=' + encodeURIComponent(edicion));
        }
        if (categoria) {
            p.push('categoria=' + encodeURIComponent(categoria));
        }
        if (resultado && resultado !== 'todas') {
            p.push('resultado=' + encodeURIComponent(resultado));
        }
        return '#/home?' + p.join('&');
    }

    var vista = null;
    var turnoVista = 0;

    function cerrarVista() {
        if (vista) {
            vista.remove();
            vista = null;
        }
        document.documentElement.classList.remove('premios-vista-abierta');
    }

    function enVista() {
        return /^#\/home/i.test(window.location.hash || '') && parametros().get('premios') === '1';
    }

    // Justo debajo de la cabecera de Jellyfin (su alto cambia según la pantalla y la portada).
    function colocarVista() {
        if (!vista) {
            return;
        }
        var abajo = 0;
        document.querySelectorAll('.skinHeader, .headerTop, header').forEach(function (h) {
            var r = h.getBoundingClientRect();
            if (r.height > 0 && r.top < 5) {
                abajo = Math.max(abajo, r.bottom);
            }
        });
        vista.style.top = Math.max(Math.round(abajo), 64) + 'px';
    }
    window.addEventListener('resize', colocarVista);

    function contenedorVista() {
        if (!vista || !vista.isConnected) {
            vista = el('div', 'premios-vista');
            vista.setAttribute('role', 'main');
            document.body.appendChild(vista);
        }
        colocarVista();
        document.documentElement.classList.add('premios-vista-abierta');
        vista.textContent = '';
        vista.scrollTop = 0;
        return vista;
    }

    function migas(caja, premio, edicion) {
        var nav = el('nav', 'premios-migas');
        nav.setAttribute('aria-label', 'Ruta');
        nav.appendChild(enlaceOTexto(hrefVista(), null, 'Premios'));
        if (premio) {
            nav.appendChild(document.createTextNode(' › '));
            nav.appendChild(enlaceOTexto(edicion ? hrefVista(premio) : null, null, premio));
        }
        if (edicion) {
            nav.appendChild(document.createTextNode(' › '));
            nav.appendChild(el('span', null, edicion));
        }
        caja.appendChild(nav);
    }

    function cabecera(caja, titulo, descripcion, resumen) {
        caja.appendChild(el('h1', 'premios-vista-titulo', titulo));
        if (resumen) {
            caja.appendChild(el('p', 'premios-vista-resumen', resumen));
        }
        if (descripcion) {
            caja.appendChild(el('p', 'premios-vista-descripcion', descripcion));
        }
    }

    function datosTitulos(ids) {
        var c = cliente();
        if (!c || !ids.length) {
            return Promise.resolve(new Map());
        }
        var trozos = [];
        for (var i = 0; i < ids.length; i += 150) {
            trozos.push(ids.slice(i, i + 150));
        }
        return Promise.all(trozos.map(function (t) {
            return c.getItems(c.getCurrentUserId(), {
                Ids: t.join(','), Fields: 'ProductionYear,ProductionLocations,Overview,RunTimeTicks', EnableImageTypes: 'Primary,Backdrop,Logo,Thumb', ImageTypeLimit: 1
            });
        })).then(function (rs) {
            var m = new Map();
            rs.forEach(function (r) {
                (r.Items || []).forEach(function (i) { m.set(normId(i.Id), i); });
            });
            return m;
        });
    }

    function tarjeta(item, info, categoria, edicionDeLaFila) {
        var a = el('a', 'premios-tarjeta');
        a.href = enlace(item.Id, false);
        var poster = el('div', 'premios-poster');
        var tag = item.ImageTags && item.ImageTags.Primary;
        if (tag) {
            var c = cliente();
            poster.style.backgroundImage = 'url("' + c.getUrl('Items/' + item.Id + '/Images/Primary', { maxHeight: 480, quality: 90, tag: tag }) + '")';
        } else {
            poster.appendChild(el('span', 'premios-poster-texto', item.Name));
        }
        var gano = categoria ? ganoEn(info, categoria) : info.Ganadas > 0;
        if (gano && config.MostrarBanda) {
            var banda = el('div', 'premios-banda');
            banda.setAttribute('aria-label', config.TextoBanda);
            banda.appendChild(el('span', null, config.TextoBanda));
            poster.appendChild(banda);
        }
        a.appendChild(poster);
        a.appendChild(el('div', 'premios-tarjeta-titulo', item.Name));
        var linea = [edicionDeLaFila ? edicionDeLaFila : item.ProductionYear].filter(Boolean).join(' · ');
        if (linea) {
            a.appendChild(el('div', 'premios-tarjeta-anio', String(linea)));
        }
        var tmp = el('div');
        pintarCategorias(tmp, info, categoria);
        if (tmp.firstChild) {
            a.appendChild(tmp.firstChild);
        }
        return a;
    }

    function pintarPremios(caja, r) {
        migas(caja);
        cabecera(caja, 'Premios', null, plural(r.Premios.length, 'premio', 'premios') + ' con películas o series de la videoteca');
        var rejilla = el('div', 'premios-rejilla-premios');
        r.Premios.forEach(function (p) {
            var a = el('a', 'premios-ficha-premio');
            a.href = hrefVista(p.Nombre);
            a.appendChild(el('span', 'premios-ficha-premio-nombre', p.Nombre));
            a.appendChild(el('span', 'premios-ficha-premio-datos',
                plural(p.Ediciones, 'edición', 'ediciones') + ' · ' + plural(p.Titulos, 'título', 'títulos')
                + (p.Tipo === 'lista' ? ' · lista' : '')));
            rejilla.appendChild(a);
        });
        caja.appendChild(rejilla);
    }

    function pintarEdiciones(caja, r) {
        migas(caja, r.Premio);
        cabecera(caja, r.Premio, r.Descripcion, plural(r.Ediciones.length, 'edición', 'ediciones'));
        var rejilla = el('div', 'premios-rejilla-ediciones');
        r.Ediciones.forEach(function (e) {
            var a = el('a', 'premios-ficha-premio');
            a.href = hrefVista(r.Premio, e.Edicion);
            a.appendChild(el('span', 'premios-ficha-premio-nombre', e.Edicion));
            a.appendChild(el('span', 'premios-ficha-premio-datos', plural(e.Titulos, 'título', 'títulos')
                + (e.Ganadoras ? ' · ' + e.Ganadoras + (e.Ganadoras === 1 ? ' ganadora' : ' ganadoras') : '')));
            rejilla.appendChild(a);
        });
        caja.appendChild(rejilla);
    }

    /* Ficha de la película seleccionada, arriba, como el banner de la portada: fondo, logo, año · país ·
       duración · notas, y la sinopsis recortada. Como mucho media pantalla. */

    var notasFa = new Map();

    function notaFa(id) {
        if (notasFa.has(id)) {
            return notasFa.get(id);
        }
        var c = cliente();
        var p = Promise.resolve(null);
        if (c && typeof c.accessToken === 'function') {
            p = fetch(window.location.origin + '/wholphin/ratings/' + id, {
                headers: { Authorization: 'MediaBrowser Token="' + c.accessToken() + '"' }
            }).then(function (r) { return r.ok ? r.json() : null; }).then(function (j) {
                var fa = j && (j.ratings || []).filter(function (x) { return x.short === 'FA'; })[0];
                return fa ? fa.value : null;
            }).catch(function () { return null; });
        }
        notasFa.set(id, p);
        return p;
    }

    function imagen(item, tipo, ancho) {
        var c = cliente();
        if (tipo === 'Backdrop') {
            var t = (item.BackdropImageTags || [])[0];
            return t ? c.getUrl('Items/' + item.Id + '/Images/Backdrop/0', { maxWidth: ancho, quality: 82, tag: t }) : null;
        }
        var tag = item.ImageTags && item.ImageTags[tipo];
        return tag ? c.getUrl('Items/' + item.Id + '/Images/' + tipo, { maxWidth: ancho, quality: 90, tag: tag }) : null;
    }

    function duracionTexto(item) {
        var min = item.RunTimeTicks ? Math.round(item.RunTimeTicks / 600000000) : 0;
        if (!min || item.Type === 'Series') {
            return '';
        }
        return min >= 60 ? Math.floor(min / 60) + ' h ' + (min % 60) + ' min' : min + ' min';
    }

    function pintarHeroe(heroe, item) {
        if (!item || heroe.getAttribute('data-id') === item.Id) {
            return;
        }
        heroe.setAttribute('data-id', item.Id);
        var fondo = imagen(item, 'Backdrop', 1920) || imagen(item, 'Thumb', 1920);
        heroe.style.backgroundImage = fondo ? 'url("' + fondo + '")' : '';
        var info = heroe.querySelector('.premios-heroe-info');
        info.textContent = '';
        var logo = imagen(item, 'Logo', 800);
        if (logo) {
            var im = el('img', 'premios-heroe-logo');
            im.alt = item.Name;
            im.src = logo;
            info.appendChild(im);
        } else {
            info.appendChild(el('h2', 'premios-heroe-titulo', item.Name));
        }
        var meta = el('div', 'premios-heroe-meta');
        [item.ProductionYear, (item.ProductionLocations || [])[0], duracionTexto(item)].filter(Boolean).forEach(function (t) {
            meta.appendChild(el('span', null, String(t)));
        });
        var fa = el('span', 'premios-heroe-nota');
        meta.appendChild(fa);
        if (typeof item.CommunityRating === 'number') {
            var imdb = el('span', 'premios-heroe-nota');
            imdb.appendChild(el('b', 'premios-heroe-imdb', 'IMDb'));
            imdb.appendChild(document.createTextNode(' ' + item.CommunityRating.toFixed(1).replace('.', ',')));
            meta.appendChild(imdb);
        }
        info.appendChild(meta);
        if (item.Overview) {
            info.appendChild(el('p', 'premios-heroe-sinopsis', item.Overview.replace(/\s*\(FILMAFFINITY\)\s*$/i, '')));
        }
        notaFa(item.Id).then(function (v) {
            if (v != null && heroe.getAttribute('data-id') === item.Id) {
                fa.appendChild(el('b', 'premios-heroe-fa', 'FA'));
                fa.appendChild(document.createTextNode(' ' + Number(v).toFixed(1).replace('.', ',')));
            }
        });
    }

    function crearHeroe(caja) {
        var heroe = el('section', 'premios-heroe');
        heroe.setAttribute('aria-label', 'Película seleccionada');
        heroe.appendChild(el('div', 'premios-heroe-velo'));
        heroe.appendChild(el('div', 'premios-heroe-info'));
        caja.appendChild(heroe);
        return heroe;
    }

    function pintarEdicion(caja, r, items) {
        var titulo = r.Edicion ? r.Premio + ' ' + r.Edicion : r.Premio + ' · ' + sinLista(r.Categoria);
        migas(caja, r.Premio, r.Edicion || null);
        var heroe = crearHeroe(caja);
        var primero = r.Elementos.map(function (e) { return items.get(normId(e.ItemId)); }).filter(Boolean)[0];
        pintarHeroe(heroe, primero);
        var ganadoras = r.Elementos.filter(function (e) { return r.Categoria ? ganoEn(e, r.Categoria) : e.Ganadas > 0; }).length;
        cabecera(caja, titulo, r.Descripcion, plural(r.Elementos.length, 'título', 'títulos')
            + (ganadoras ? ' · ' + ganadoras + (ganadoras === 1 ? ' ganadora' : ' ganadoras') : ''));

        // Pestañas (Ganadoras · Todas) y categorías
        var barra = el('div', 'premios-barra');
        var hayGanadoras = r.Resultado === 'ganadora' || r.Elementos.some(function (e) { return e.Ganadas > 0; });
        var pestanas = el('div', 'premios-chips');
        pestanas.setAttribute('role', 'tablist');
        [['todas', 'Todas'], ['ganadora', 'Ganadoras']].forEach(function (p) {
            if (p[0] === 'ganadora' && !hayGanadoras) {
                return;
            }
            var a = el('a', 'premios-chip', p[1]);
            a.href = hrefVista(r.Premio, r.Edicion, r.Categoria, p[0]);
            a.setAttribute('aria-pressed', String(r.Resultado === p[0]));
            pestanas.appendChild(a);
        });
        barra.appendChild(pestanas);
        if (r.Edicion && r.Categorias && r.Categorias.length > 1) {
            var chips = el('div', 'premios-chips premios-chips-categorias');
            chips.setAttribute('aria-label', 'Filtrar por categoría');
            [null].concat(r.Categorias).forEach(function (cat) {
                var a = el('a', 'premios-chip', cat ? corto(cat) : 'Todas las categorías');
                a.href = hrefVista(r.Premio, r.Edicion, cat, r.Resultado);
                if (cat) {
                    a.title = cat;
                }
                a.setAttribute('aria-pressed', String((r.Categoria || null) === cat));
                chips.appendChild(a);
            });
            barra.appendChild(chips);
        }
        caja.appendChild(barra);

        var rejilla = el('div', 'premios-rejilla');
        r.Elementos.forEach(function (e) {
            var item = items.get(normId(e.ItemId));
            if (item) {
                var t = tarjeta(item, e, r.Categoria, r.Edicion ? null : e.Edicion);
                var espera = null;
                var mostrar = function () {
                    clearTimeout(espera);
                    espera = setTimeout(function () { pintarHeroe(heroe, item); }, 120);
                };
                t.addEventListener('mouseenter', mostrar);
                t.addEventListener('focus', mostrar);
                t.addEventListener('mouseleave', function () { clearTimeout(espera); });
                rejilla.appendChild(t);
            }
        });
        if (!rejilla.firstChild) {
            rejilla.appendChild(el('p', 'premios-vista-resumen', 'No hay títulos con este filtro.'));
        }
        caja.appendChild(rejilla);
    }

    function abrirVista() {
        if (!enVista()) {
            cerrarVista();
            return false;
        }
        var miTurno = ++turnoVista;
        var q = parametros();
        var ruta = 'Premios/Vista?' + ['premio', 'edicion', 'categoria', 'resultado']
            .filter(function (k) { return q.get(k); })
            .map(function (k) { return k + '=' + encodeURIComponent(q.get(k)); }).join('&');
        var caja = contenedorVista();
        caja.appendChild(el('p', 'premios-vista-resumen', 'Cargando…'));
        cargarConfig().then(function () {
            return getJSON(ruta);
        }).then(function (r) {
            if (miTurno !== turnoVista || !enVista()) {
                return null;
            }
            if (r.Preparando) {
                // El índice de premios se está preparando (tras arrancar Jellyfin): se vuelve a preguntar.
                caja.textContent = '';
                caja.appendChild(el('p', 'premios-vista-resumen', 'Preparando los premios… (tras reiniciar el servidor tarda alrededor de un minuto)'));
                setTimeout(function () {
                    if (miTurno === turnoVista && enVista()) {
                        abrirVista();
                    }
                }, 4000);
                return null;
            }
            if (r.Premios) {
                caja.textContent = '';
                pintarPremios(caja, r);
                return null;
            }
            if (r.Ediciones) {
                caja.textContent = '';
                pintarEdiciones(caja, r);
                return null;
            }
            return datosTitulos((r.Elementos || []).map(function (e) { return normId(e.ItemId); })).then(function (items) {
                if (miTurno !== turnoVista || !enVista()) {
                    return;
                }
                caja.textContent = '';
                pintarEdicion(caja, r, items);
            });
        }).catch(function (e) {
            caja.textContent = '';
            caja.appendChild(el('p', 'premios-vista-resumen', 'No se han podido cargar los premios.'));
            if (window.console) {
                console.debug('[Premios]', e);
            }
        });
        return true;
    }

    /* ---------- Ciclo ---------- */

    function limpiar(idActual) {
        if (observador) {
            observador.disconnect();
            observador = null;
        }
        document.querySelectorAll('.premios-seccion').forEach(function (s) {
            if (s.getAttribute('data-premios-item') !== idActual) {
                s.remove();
            }
        });
        document.querySelectorAll('.premios-banda').forEach(function (b) {
            b.remove();
        });
        document.querySelectorAll('.premios-barra, .premios-cats').forEach(function (n) {
            n.remove();
        });
        document.querySelectorAll('.premios-fuera').forEach(function (n) {
            n.classList.remove('premios-fuera');
        });
    }

    function esperarPagina(intentos) {
        return new Promise(function (resolver) {
            (function probar(n) {
                var p = paginaVisible();
                if (p || n <= 0) {
                    resolver(p);
                    return;
                }
                setTimeout(function () { probar(n - 1); }, 150);
            })(intentos);
        });
    }

    // Abrir la biblioteca Premios lleva a la vista de premios (la biblioteca ya no tiene colecciones).
    function redirigirBiblioteca() {
        var q = parametros();
        var h = window.location.hash || '';
        var id = q.get('parentId') || q.get('topParentId') || (/details/i.test(h) ? q.get('id') : null);
        if (!id || enVista()) {
            return;
        }
        cargarConfig().then(function (c) {
            if (c.BibliotecaId && normId(c.BibliotecaId) === normId(id)) {
                window.location.replace(window.location.pathname + window.location.search + hrefVista());
            }
        }).catch(function () { });
    }

    function procesar() {
        var miTurno = ++turno;
        redirigirBiblioteca();
        if (abrirVista()) {
            limpiar(null);
            return;
        }
        var id = idDeRuta();
        limpiar(id);
        if (!id) {
            return;
        }

        Promise.all([cargarConfig(), datosDe(id), esperarPagina(40)]).then(function (r) {
            var datos = r[1];
            var pagina = r[2];
            if (miTurno !== turno || !pagina || idDeRuta() !== id) {
                return;
            }
            if (config.MostrarBloqueFicha && datos.Premios && datos.Premios.length
                && !pagina.querySelector('.premios-seccion[data-premios-item="' + id + '"]')) {
                pintarBloque(pagina, id, datos);
            }
            if (datos.EsPersona && config.MostrarBloqueFicha) {
                return getJSON('Premios/Personas/' + id).then(function (r) {
                    if (miTurno === turno && idDeRuta() === id && r.Premios && r.Premios.length
                        && !pagina.querySelector('.premios-seccion[data-premios-item="' + id + '"]')) {
                        pintarBloque(pagina, id, { Premios: r.Premios, persona: true });
                    }
                });
            }
            if (datos.EsEdicion) {
                return getJSON('Premios/Colecciones/' + id + '/Candidaturas').then(function (cands) {
                    if (miTurno === turno && idDeRuta() === id && cands.Elementos && cands.Elementos.length) {
                        vigilarEdicion(pagina, id, cands);
                    }
                });
            }
            if (config.MostrarBanda && datos.EsCategoria && datos.Ganadoras && datos.Ganadoras.length) {
                vigilarBandas(pagina, new Set(datos.Ganadoras.map(normId)));
            }
        }).catch(function (e) {
            if (window.console) {
                console.debug('[Premios]', e);
            }
        });
    }

    var programado = null;
    function programar() {
        clearTimeout(programado);
        programado = setTimeout(procesar, 50);
    }

    document.addEventListener('viewshow', programar);
    window.addEventListener('hashchange', programar);
    window.addEventListener('popstate', programar);
    programar();
})();
