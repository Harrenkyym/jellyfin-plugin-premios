/*
 * Plugin «Premios» para Jellyfin web.
 * - Ficha de película/serie: bloque propio «Premios y nominaciones»; cada premio enlaza a su colección
 *   (categoría) y a su carpeta (edición) de la biblioteca Premios.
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

    function agrupar(premios) {
        var grupos = [];
        var porClave = new Map();
        premios.forEach(function (p) {
            var clave = p.Nombre + '\u0000' + p.Edicion;
            var g = porClave.get(clave);
            if (!g) {
                g = { nombre: p.Nombre, edicion: p.Edicion, edicionId: p.EdicionId, premioId: p.PremioId, items: [] };
                porClave.set(clave, g);
                grupos.push(g);
            }
            g.items.push(p);
        });
        grupos.forEach(function (g) {
            g.items.sort(function (a, b) {
                return (b.Ganadora ? 1 : 0) - (a.Ganadora ? 1 : 0);
            });
        });
        return grupos;
    }

    function pintarBloque(pagina, id, datos) {
        var seccion = el('div', 'verticalSection detailVerticalSection premios-seccion');
        seccion.setAttribute('data-premios-item', id);

        var ganadas = datos.Premios.filter(function (p) { return p.Ganadora; }).length;
        var titulo = el('h2', 'sectionTitle sectionTitle-cards padded-right premios-titulo', config.TituloBloque);
        var resumen = el('span', 'premios-resumen',
            ganadas + (ganadas === 1 ? ' premio' : ' premios') + ' · '
            + (datos.Premios.length - ganadas) + (datos.Premios.length - ganadas === 1 ? ' nominación' : ' nominaciones'));
        titulo.appendChild(resumen);
        seccion.appendChild(titulo);

        var lista = el('div', 'premios-lista');
        agrupar(datos.Premios).forEach(function (g) {
            var fila = el('div', 'premios-fila');
            var cab = el('div', 'premios-edicion');
            cab.appendChild(enlaceOTexto(g.premioId, 'premios-nombre', g.nombre, true));
            cab.appendChild(document.createTextNode(' '));
            cab.appendChild(enlaceOTexto(g.edicionId, 'premios-anio', g.edicion, true));
            fila.appendChild(cab);

            var chips = el('div', 'premios-chips');
            g.items.forEach(function (p) {
                var chip = enlaceOTexto(p.ColeccionId, 'premios-chip ' + (p.Ganadora ? 'premios-chip--ganadora' : 'premios-chip--nominada'));
                chip.title = (p.Ganadora ? 'Ganadora' : 'Nominada') + ' · ' + p.Nombre + ' ' + p.Edicion + ' · ' + p.Categoria;
                var icono = el('span', 'material-icons premios-icono', p.Ganadora ? 'emoji_events' : 'star_outline');
                icono.setAttribute('aria-hidden', 'true');
                chip.appendChild(icono);
                chip.appendChild(el('span', 'premios-categoria', p.Categoria));
                chips.appendChild(chip);
            });
            fila.appendChild(chips);
            lista.appendChild(fila);
        });
        seccion.appendChild(lista);

        var ancla = pagina.querySelector('.itemDetailsGroup');
        if (ancla && ancla.parentNode) {
            ancla.parentNode.insertBefore(seccion, ancla.nextSibling);
        } else {
            var sec = pagina.querySelector('.detailPageSecondaryContainer');
            if (!sec) {
                return false;
            }
            sec.insertBefore(seccion, sec.firstChild);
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
