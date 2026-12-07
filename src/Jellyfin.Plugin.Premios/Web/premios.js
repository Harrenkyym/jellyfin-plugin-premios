/*
 * Plugin «Premios» para Jellyfin web.
 * - Ficha de película/serie: bloque propio «Premios y nominaciones» después del reparto, una línea por
 *   premio y edición (estilo FilmAffinity): premios ganados por nombre y nominaciones como número.
 *   La línea enlaza a la edición en la biblioteca Premios; cada categoría ganada, a su colección.
 * - Colección de categoría de la biblioteca Premios: banda «GANADORA» en el póster de la ganadora.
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

    function enlaceOTexto(id, clase, texto, esCarpeta) {
        var n;
        if (id) {
            n = el('a', clase, texto);
            n.href = enlace(id, esCarpeta);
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
                g = { nombre: p.Nombre, edicion: p.Edicion, enlace: p.EdicionId || p.PremioId || null,
                    ganadas: [], nominadas: [], pos: i };
                porClave.set(clave, g);
                grupos.push(g);
            }
            (p.Ganadora ? g.ganadas : g.nominadas).push(p);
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
    function pintarLinea(g) {
        var fila = el('div', 'premios-linea' + (g.ganadas.length ? ' premios-linea--ganadora' : ''));
        fila.appendChild(el('span', 'premios-anio', g.edicion));

        var cuerpo = el('span', 'premios-texto');
        cuerpo.appendChild(enlaceOTexto(g.enlace, 'premios-nombre', g.nombre, true));
        var total = g.ganadas.length + g.nominadas.length;

        if (g.ganadas.length) {
            cuerpo.appendChild(document.createTextNode(
                g.ganadas.length > 1 ? ': ' + plural(g.ganadas.length, 'premio', 'premios') + ': ' : ': '));
            g.ganadas.forEach(function (p, i) {
                if (i) {
                    cuerpo.appendChild(document.createTextNode(', '));
                }
                cuerpo.appendChild(enlaceOTexto(p.ColeccionId, 'premios-categoria', p.Categoria, false));
            });
            if (total > g.ganadas.length) {
                cuerpo.appendChild(document.createTextNode('. '));
                cuerpo.appendChild(el('span', 'premios-nominaciones', plural(total, 'nominación', 'nominaciones')));
            }
        } else if (total === 1) {
            cuerpo.appendChild(document.createTextNode(': nominada a '));
            cuerpo.appendChild(enlaceOTexto(g.nominadas[0].ColeccionId, 'premios-categoria', g.nominadas[0].Categoria, false));
        } else {
            cuerpo.appendChild(document.createTextNode(': '));
            cuerpo.appendChild(el('span', 'premios-nominaciones', plural(total, 'nominación', 'nominaciones')));
        }
        cuerpo.title = g.ganadas.concat(g.nominadas).map(function (p) {
            return (p.Ganadora ? '🏆 ' : '· ') + p.Categoria;
        }).join('\n');
        fila.appendChild(cuerpo);
        return fila;
    }

    function pintarBloque(pagina, id, datos) {
        var seccion = el('div', 'verticalSection detailVerticalSection premios-seccion');
        seccion.setAttribute('data-premios-item', id);

        var ganadas = datos.Premios.filter(function (p) { return p.Ganadora; }).length;
        var titulo = el('h2', 'sectionTitle sectionTitle-cards padded-right premios-titulo', config.TituloBloque);
        titulo.appendChild(el('span', 'premios-resumen',
            plural(ganadas, 'premio', 'premios') + ' · ' + plural(datos.Premios.length, 'nominación', 'nominaciones')));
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

    function procesar() {
        var miTurno = ++turno;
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
