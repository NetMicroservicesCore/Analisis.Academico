# Diseño del dashboard de Análisis Académico

Esta guía define la presentación del [CU-00](requirements.md). La lectura comienza por las cifras del programa y termina en los detalles que explican el resultado.

## Composición de la vista

| Orden | Presentación | Decisión que apoya |
| --- | --- | --- |
| 1 | Encabezado con programa, cuatrimestre, filtros etiquetados, fuente, fecha de corte y selector de tema. En el prototipo, mostrar «Datos de demostración». | Confirmar qué población y periodo se están consultando. |
| 2 | Tarjetas de superficie para inicio, conclusión, acreditación completa, una o dos no acreditadas, bajas y no continuidad. Incluir cifra principal, unidad y desglose por mujeres y hombres. | Localizar el indicador que requiere atención. |
| 3 | Barras horizontales por motivo, con vistas diferenciadas para bajas y no continuidad. Usar etiquetas directas y mostrar los conteos por sexo. | Identificar las causas más frecuentes entre las registradas. |
| 4 | Panel de perfil con selector de dimensión. Para origen, elegir estado y leer municipios; para edad y año de egreso, conservar el orden natural. | Entender la composición de la población seleccionada. |
| 5 | Comparación por asignatura y resumen por grupo, con una tabla equivalente. Identificar escala, unidad y población. | Localizar diferencias de aprovechamiento e interpretar su magnitud. |

## Superficies, interacción y temas

- Definir colores de fondo, superficie, texto, borde y acento mediante variables CSS para los temas claro y oscuro. Aplicar inicialmente la preferencia del sistema y conservar la elección manual en el navegador.
- Usar superficies con borde fino, separación consistente y cifras alineadas. Al pasar el puntero sobre cada tarjeta, iluminar su borde con el color de acento sin desplazar el contenido. Usar foco visible para controles y realce de la tarjeta cuando contiene el foco. En pantallas táctiles, toda cifra y acción debe estar disponible sin pasar el puntero.
- Durante una espera real, usar tarjetas esqueleto (skeleton cards) con las dimensiones finales. Anunciar la carga, ocultar el esqueleto a los lectores de pantalla y respetar la preferencia de movimiento reducido. Al finalizar, sustituirlo por contenido, estado vacío o error.
- En móvil, apilar las tarjetas y permitir que las tablas anchas se desplacen dentro de su contenedor. Verificar la lectura a 360 px y en escritorio. En ambos temas, comprobar contraste de texto y controles, navegación con teclado y lectura de gráficos mediante etiquetas y una alternativa textual.

## Recursos entregados con la aplicación

- Instalar la familia Roboto de Google Fonts en el proyecto y servir los archivos locales desde wwwroot mediante @font-face, con font-display: swap, fuente de respaldo y su licencia.
- Font Awesome es opcional. Si se adopta, distribuir los iconos utilizados y su licencia con el proyecto. Dar nombre accesible a los controles que solo tengan icono.
- Nombrar la hoja principal **main-css**. Mantener la fuente editable en `wwwroot/css/main-css.css` y generar `wwwroot/css/main-css.min.css` para producción. Cargar únicamente la variante correspondiente al entorno desde el layout.
- Tailwind CSS es opcional. Si se elige, compilar sus clases durante la construcción del paquete minificado. Verificar en el navegador que estilos, fuentes e iconos se sirven desde el proyecto sin solicitudes a CDN.

## Línea visual del CU-00

Usar superficies blancas sobre gris azulado y, en modo oscuro, superficies azul pizarra. Reservar el índigo para la acción principal, el foco y la primera serie. Usar turquesa para la segunda serie y acompañar los colores con etiquetas. Roboto local: cuerpo de 14 px, etiquetas de 12–13 px, títulos de sección de 18 px y título de página de 22–30 px.

En escritorio, disponer navegación lateral, filtros, seis indicadores y dos gráficas de síntesis antes de los desgloses. En tableta la navegación pasa arriba; en móvil los paneles se apilan y la navegación permite desplazamiento horizontal dentro de su contenedor. Mantener áreas de control cómodas aunque el texto sea compacto.

Servir Chart.js desde el proyecto con su licencia. Usar barras agrupadas para comparar sexos, anillo para composición, y barras horizontales para causas y medias. Mostrar la escala completa de 0 a 10 para calificaciones. Conservar cifras textuales, actualizar ejes al cambiar de tema y respetar movimiento reducido. Las tarjetas reservan su tamaño y muestran esqueletos durante la carga inicial y la navegación por filtros; liberar la vista al estar lista, sin imponer una demora fija.

## Identidad del sistema

Usar SAMMVS en la navegación y el nombre Sistema Analítico del Modelo Mixto Virtual Síncrona en el encabezado. El emblema es el busto del cardenal en PNG transparente, de 48 px en la barra, con las mismas proporciones en ambos temas.

El cardenal lleva una placa de vidrio neutro con reflejo diagonal, borde fino y sombra suave. Adaptar la transparencia al tema y realzar el borde al pasar el puntero o enfocar el enlace con teclado.

Las tarjetas de trayectoria y las seis tarjetas informativas del perfil de bachillerato tienen un acabado satinado. Al entrar el puntero, un reflejo diagonal pasa una vez durante 650 ms por debajo del contenido. En dispositivos táctiles, durante la carga o con movimiento reducido, usar el acabado estático. Verificar contraste mínimo de 4.5:1 en cifras y etiquetas en ambos temas.

Mostrar UTTT bajo SAMMVS junto al cardenal. Animar una vez el llenado del anillo cuando entre en pantalla y mostrarlo completo con movimiento reducido. Usar encabezados diferenciados, filas alternadas y totales destacados en las tablas de distribución.

## Manager de bachilleratos

En [CU-02](CU-02-manager-bachilleratos.md), las medias por bachillerato se representan con barras verticales de escala fija 0–10. La gráfica y la tabla comparten orden descendente y paginación. Mostrar el número de estudiantes junto al promedio y aplicar las tarjetas de superficie y los estados de carga de SAMMVS.

En Manager, agrupar los seis indicadores del plantel en tarjetas de superficie compactas. En el ranking usar flecha ascendente verde para la mayor media y descendente roja para la menor, con etiqueta accesible en ambos temas.
