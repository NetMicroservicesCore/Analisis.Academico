# CU-01 · Importar matrícula desde Excel a MongoDB Atlas

**Estado:** implementado en ux-dev. La verificación en el clúster institucional requiere configuración de Atlas. **Actor:** operador escolar. **Objetivo:** verificar un libro completo, revisar qué datos se guardarían y confirmar su registro en las ocho colecciones académicas. **Resultado:** un lote confirmado con acuse o un rechazo con incidencias localizables. El objeto del guardado son los documentos mapeados. El archivo binario se usa como insumo temporal.

## Alcance y contrato de entrada

- Un archivo XLSX por operación. La hoja fuente es **Base de datos**. Las otras cinco hojas son resúmenes de consulta y no generan documentos. La primera fila contiene encabezados; una fila de datos representa una matrícula en el periodo del lote.
- Antes de validar, el operador indica el periodo escolar mediante un valor institucional controlado. Registrar por separado la fecha del corte si la institución la proporciona. El número de cuatrimestre del grupo permanece como atributo académico. El nombre del archivo no es fuente autorizada de periodo o modalidad.
- El alcance de esta versión es la matrícula de la hoja fuente. La pantalla identifica explícitamente ese alcance antes de confirmar. **P-130 pendiente:** no filtrar por la palabra «virtual», no asignar automáticamente la modalidad SAMMVS ni usar 130 como cantidad esperada. Una publicación posterior de indicadores SAMMVS requerirá la regla aprobada. El CU-00 conserva su fuente de demostración.
- Este caso sigue [la arquitectura del monolito](architecture.md). Razor y controladores MVC presentan el flujo, Application controla sus transiciones, Domain define las reglas del lote e Infrastructure aporta almacenamiento temporal, lector XLSX y adaptador Atlas. Las operaciones se comunican en proceso. Véanse [la guía de carga MVC](minimal-api-file-upload.md) y [el orquestador SDD](orchestrator.md).

## Flujo de la interfaz y reglas de transición

| Estado visible | Qué ve o hace el operador | Condición que aplica el servidor |
| --- | --- | --- |
| 1. Selección | Elige periodo y archivo mediante selector o arrastrar y soltar. Revisa nombre y tamaño y pulsa **Cargar archivo**. | Comprobar antifalsificación y límites de admisión. Crear un identificador opaco asociado al navegador y al contexto. |
| 2. Recibiendo | Ve progreso de transferencia, bytes enviados y opción de cancelar. Validar y guardar están deshabilitados. | Solo recibir, contar bytes y proteger el recurso temporal. Prohibido abrir hojas, procesar filas o escribir datos académicos durante la transferencia. |
| 3. Archivo recibido | Se muestra el acuse de recepción y comienza la validación. Un 100 % en el navegador aún puede mostrar «Esperando confirmación del servidor». | Exigir fin satisfactorio de la petición, recepción íntegra y cierre correcto del temporal. Comprobar longitud cuando esté disponible y fijar huella SHA-256 sobre los bytes completos. Una desconexión descarta el parcial. |
| 4. Validando | Ve la etapa activa: estructura, filas, referencias y conciliación. | Leer la copia inmutable. Hacer las consultas necesarias para resolver catálogos y detectar conflictos. Producir diagnóstico y plan de escritura sin mutar las colecciones académicas. |
| 5a. Requiere corrección | Ve cantidad de errores y un listado por hoja, fila, columna, código y acción sugerida. Puede reemplazar el archivo. | Un error bloqueante invalida el lote completo. Una nueva selección crea una revisión y revoca la anterior. |
| 5b. Listo para guardar | Revisa periodo, alcance, filas válidas, avisos y proyección de altas, coincidencias y cambios por colección. Pulsa **Guardar en Atlas** y confirma ese resumen. | Habilitar únicamente con informe completo, cero errores, misma sesión anónima, periodo, archivo y versión de reglas. Cambiar cualquiera de ellos exige nueva validación. Salir sin confirmar deja Atlas intacto. |
| 6. Guardando | Ve progreso de operación y el botón queda inactivo. Una recarga recupera el estado del lote. | Aceptar una sola confirmación efectiva. Verificar permisos y precondiciones de nuevo. Un conflicto posterior a la vista previa exige revalidación. |
| 7. Guardado | Ve folio, periodo, fecha y conteos efectivos por colección. | Emitir éxito después del commit y de conciliar el resultado. Si la respuesta se pierde, consultar el resultado por folio antes de reintentar. |
| Cancelado, vencido o fallido | Ve qué ocurrió y si procede volver a cargar, validar o consultar el folio. | Limpiar temporales según retención; rechazar confirmaciones antiguas. Tras iniciar el commit, resolver primero su resultado antes de ofrecer un reintento. |

**Interfaz SAMMVS.** Reutilizar la barra con el cardenal y UTTT, Roboto local, temas claro y oscuro, superficies y estilos de [ui-design.md](ui-design.md). Distribuir la página en selección, validación y confirmación. Reservar el color de acción principal para el siguiente paso permitido. Usar barra de progreso para transferencia medible y un indicador indeterminado cuando se desconozca el avance. Los esqueletos solo cubren bloques aún pendientes. Anunciar cambios mediante texto accesible, mantener foco y controles de teclado, respetar movimiento reducido y apilar controles en móvil. Mostrar totales agregados y errores accionables sin exhibir expedientes completos.

## Mapeo de las 52 columnas

Dentro de cada fila los nombres se corresponden **en el mismo orden**. Los identificadores de catálogo se resuelven después de normalizar y comprobar las claves; ningún ObjectId proviene del Excel.

| Columnas de Base de datos | Colección y campos de destino | Regla |
| --- | --- | --- |
| ProgramaEducativo | programas_educativos.programaEducativo | Resolver un solo documento por nombre del programa. |
| Descripcion | alumnos.descripcionPrograma | Conservar en cada matrícula la denominación de su fila (título, especialización o sufijo). Las variantes comparten programaEducativoId. No inferir modalidad ni aplicar P-130. |
| Grupo, Cuatrimestre, NombreLargo, Abreviatura, Nivel, Campus | grupos: nombreGrupo, cuatrimestre, nombreLargo, abreviatura, nivel, campus | Cuatrimestre entero ≥ 0. Resolver programaEducativoId desde el catálogo o admitir null según la regla de faltantes. |
| Matricula | alumnos: _id y matricula | Una única cadena canónica para ambos y para alumnoId en cada detalle. |
| Correo Institucional, Status, NombreCompleto, ApPaterno, ApMaterno, Nombre, Sexo, CURP | alumnos: correoInstitucional, status, nombreCompleto, apellidoPaterno, apellidoMaterno, nombre, sexo, curp | Aplicar obligatorios y enumeraciones del esquema. Conservar acentos de nombres. |
| Nacionalidad, Municipio de Nacimiento, EstadoNacimiento, PaisNacimiento | alumnos: nacionalidad, lugarNacimiento.municipio, lugarNacimiento.estado, lugarNacimiento.pais | Lugar de nacimiento del estudiante. |
| Email, EstadoCivil, FechaNacimiento, Edad | alumnos: email, estadoCivil, fechaNacimiento, edad | Fecha BSON, edad entera no negativa o null. Discrepancia de edad respecto de un corte conocido genera aviso. |
| NombreMadre, NivelEstudiosMadre, NombrePadre, NivelEstudiosPadre, IngresosFamiliares | padres_familia: nombreMadre, nivelEstudiosMadre, nombrePadre, nivelEstudiosPadre, ingresosFamiliares | Conservar categoría original. Derivar ingresoMinimo/ingresoMaximo solo mediante tabla de equivalencias aprobada. Si el límite superior es abierto, usar null. |
| PeriodoEgresoBachillerato, PeriodoIngresoBachillerato, PromedioGeneral, Tutor | datos_bachillerato: periodoEgreso, periodoIngreso, promedioGeneral, tutor | Derivar anioEgreso y anioIngreso de sus respectivas fechas válidas. Promedio de bachillerato en escala 0–10. |
| Area, Tipo, Escuela, Estado, Pais, Municipio | especialidades_bachillerato: area, tipo, escuela, estado, pais, municipio | Ubicación del plantel; tipo clasifica el bachillerato. Requerir escuela y resolver especialidadBachilleratoId para datos_bachillerato. |
| Calle, Colonia, Municipio1, Estado1, Pais1, CodigoPostal, NoExterno, NoInterno | direcciones: calle, colonia, municipio, estado, pais, codigoPostal, noExterno, noInterno | Domicilio. Conservar códigos y números de inmueble como texto, incluidos ceros iniciales verificables. |
| NombreRecados, TelefonoCasa, TelefonoMovil, TelefonoRecados | telefonos: nombreRecados, telefonoCasa, telefonoMovil, telefonoRecados | Conservar como texto. Un dato ausente nunca se convierte en cero. |

**Campos sin columna directa.** alumnos.grupoId es obligatorio y apunta al grupo resuelto. alumnos.programaEducativoId y grupos.programaEducativoId deben ser compatibles cuando existan ambos. alumnos.periodoEscolar toma el periodo del lote. Omitir alumnos.modalidad mientras carezca de fuente confirmada (campo opcional de tipo string en el fragmento). Cada detalle usa alumnoId. Los catálogos conservan su ObjectId al reutilizarlos. Confirmar antes de implementar la definición de la abreviatura BSON `S` del esquema recibido y los índices reales de Atlas.

## Validaciones y tratamiento de incidencias

| ID | Comprobación | Resultado |
| --- | --- | --- |
| VAL-01 | Verificar formato XLSX real, estructura OOXML legible, archivo no cifrado y límites configurados de tamaño recibido, expansión, filas y tiempo. Evitar ejecución de macros, fórmulas o vínculos externos. | Archivo ilegible, excedido o con contenido activo no admitido: bloqueo. No confiar en extensión ni MIME del navegador. |
| VAL-02 | Exigir hoja fuente y las 52 cabeceras de esta versión. Emparejar por encabezado normalizado, admitiendo cambios de orden y espacios periféricos. Detectar colisiones tras normalización. | Falta o duplicado: bloqueo. Columna extra: aviso y exclusión explícita del mapeo. Saltar filas totalmente vacías y contarlas aparte. |
| VAL-03 | Leer valores tipados. Para claves numéricas enteras usar representación decimal exacta; conservar texto y ceros verificables. Impedir conversiones por redondeo, notación científica ambigua o pérdida de precisión. | Matrícula vacía, ambigua o duplicada en el libro: bloqueo con filas afectadas. CURP obligatoria de 18 caracteres; conflicto de identidad entre matrícula y CURP: bloqueo. |
| VAL-04 | Normalizar espacios y mayúsculas de Alta/Baja y Hombre/Mujer/Otro. Exigir nombre y demás obligatorios de cada documento. | Valor desconocido o campo obligatorio vacío: bloqueo. Mantener Otro en el conteo de conciliación. |
| VAL-05 | Interpretar fechas tipadas con calendario del libro y regla de fecha civil consistente. Validar orden ingreso/egreso. Aceptar promedios numéricos o texto inequívocamente convertible dentro de 0–10. | Valor opcional vacío: null u omisión según el tipo. Valor presente inválido, ambiguo o fuera de rango: bloqueo; nunca sustituirlo silenciosamente por cero o null. |
| VAL-06 | Un grupo debe resolver exactamente una identidad. Propuesta de búsqueda: campus, nivel, programa, cuatrimestre y nombreGrupo. Para especialidad: escuela, ubicación, área y tipo. Exigir equivalencias aprobadas cuando haya ambigüedad. | Reutilizar coincidencia inequívoca. Crear catálogo solo con clave aprobada y datos obligatorios. Identidades de catálogo ambiguas: bloqueo, sin elegir la última fila. |
| VAL-07 | Programa vacío permitido por el esquema: conservar al alumno y reportarlo como «Sin programa» si el grupo se resuelve inequívocamente. Mantener la referencia nula cuando no exista correspondencia aprobada. | Aviso por programa ausente. Bloquear si tampoco puede resolverse el grupo obligatorio. Evitar perder las bajas al agrupar. |
| VAL-08 | Conciliar filas leídas, ignoradas, válidas e inválidas. Una fila con varios errores cuenta una vez como inválida. Separar número de alumnos del número de documentos por colección. | Inconsistencia: bloqueo. Un aviso permite confirmar tras mostrarlo. Los conteos de catálogos corresponden a claves distintas. |

**Referencia del libro revisado, no umbrales fijos.** 6,809 matrículas distintas, 6,798 altas, 11 bajas; las 11 bajas carecen de programa informado. Hay 1,184 promedios vacíos, tres escritos como texto y un valor numérico fuera del rango admitido. Con VAL-05, este último debe aparecer en el diagnóstico y bloquear la confirmación hasta corregir la fuente. Las hojas agregadas no se suman al total.

## Guardado, historial y seguridad

1. Fijar la identidad del intento con folio, huella del archivo, periodo y versión del mapeo. Aplicar exclusión de confirmaciones simultáneas y una restricción persistente de idempotencia. El mismo lote confirmado devuelve su acuse.
2. Planificar la escritura en orden de dependencia: programas y especialidades → grupos → alumnos → direcciones, teléfonos, padres y datos de bachillerato. Validar existencia de referencias y establecer unicidad de alumnoId en cada colección 1:1. Omitir detalles opcionales completamente vacíos. Nunca crear objetos de catálogo vacíos.
3. Con el esquema actual, una matrícula identifica a un alumno con un solo periodo. Para la primera versión, permitir altas nuevas y coincidencias idénticas; **bloquear la sustitución de un periodo anterior o de datos existentes divergentes** hasta acordar un modelo de inscripciones históricas y una política de actualización. Un archivo corregido constituye otro lote y pasa por validación completa.
4. El lote tiene semántica **todo o nada**. Registrar la escritura y su acuse de forma atómica, con metadatos técnicos de control separados de las ocho colecciones académicas. Diseñar y probar la estrategia con el volumen objetivo y los límites efectivos del clúster. Si el volumen excede la estrategia transaccional validada, rechazar antes de guardar. Fraccionar escrituras visibles sin mecanismo de publicación atómica incumple este contrato.
5. Proteger formularios MVC con antifalsificación. Asociar los temporales a la sesión del navegador, fuera de wwwroot, con nombre interno, caducidad y limpieza en éxito, rechazo, cancelación o vencimiento. Para réplicas del host, usar temporales y estado compartidos. Guardar credenciales Atlas en configuración secreta. Registrar folio, transición, conteos y códigos de error; omitir nombres, CURP, matrículas, domicilios, contenido de celdas y credenciales de los registros operativos.

## Criterios de aceptación y evidencia prevista

| ID | Escenario verificable | Evidencia al implementar |
| --- | --- | --- |
| CA-01-01 | Interrumpir una transferencia al 90 %, o simular 100 % en cliente sin acuse del servidor. | Integración/E2E: cero invocaciones al lector XLSX y al escritor académico; Guardar deshabilitado y confirmación directa rechazada. |
| CA-01-02 | Completar un XLSX válido, incluso con encabezados reordenados y hojas de resumen. | Integración: solo se procesan las filas de Base de datos. Aparece vista previa, sin escrituras académicas hasta confirmar. |
| CA-01-03 | Usar casos sintéticos con columna duplicada, matrícula repetida, promedio en blanco, texto numérico válido y promedio mayor a 10. | Unitarias parametrizadas: resultado de VAL-02/03/05 por caso. E2E: el operador localiza fila y columna y no puede guardar el lote con errores. |
| CA-01-04 | Confirmar dos alumnos con una escuela y un grupo comunes, datos de nacimiento y domicilio diferentes. | Integración con MongoDB compatible: un catálogo por clave, dos alumnos, detalles con alumnoId correcto y ubicaciones separadas. Comparar todos los campos contra los valores esperados del mapeo. |
| CA-01-05 | Repetir la confirmación, enviarla concurrentemente o perder la respuesta tras un commit. | Integración: un solo efecto duradero; recuperar el mismo folio y conteos. |
| CA-01-06 | Inyectar un fallo entre alumnos y detalles o modificar un catálogo tras validar. | Integración: ningún lote parcial visible, sin acuse de éxito falso. Revertir o resolver el resultado del commit y permitir el reintento seguro que corresponda. |
| CA-01-07 | Cambiar archivo o periodo, consultar un folio ajeno, confirmar un lote vencido o intentar sobrescribir otro periodo. | Seguridad/integración: servidor rechaza y conserva datos previos. Los errores no revelan expedientes. |
| CA-01-08 | Revisar selección, progreso, error, vista previa y acuse con teclado, a 360 px y en ambos temas. | E2E: los controles válidos corresponden al estado, las incidencias se leen con texto y los totales guardados coinciden con el plan confirmado. |
| CA-01-09 | Validar filas de Baja sin programa y filas con sexo Otro. | Unitarias/integración: conciliar esas filas según VAL-04/07. La validación no descarta población para alcanzar un total de 130. |

**Preparación para la siguiente etapa.** Acordar claves y equivalencias institucionales, política de correcciones e historial, límites operativos, retención, permisos y normalización del periodo. Preparar un XLSX sintético sin datos personales, con resultados esperados por campo y colección, y un entorno de prueba compatible con Atlas. Vincular tareas de interfaz, validación, persistencia y pruebas a los criterios anteriores conforme a [testing.md](testing.md). La regla P-130 queda abierta independientemente del diseño de la carga general.

## Configuración de la interfaz

La ruta `/Matricula` permite acceso anónimo. Una cookie temporal separa los lotes de cada navegador. La elección de autenticación y roles queda pendiente. Configurar los periodos admitidos en `Importacion:Periodos`, el destino institucional en `MongoDb:Database` y la conexión en `MongoDb:ConnectionString`. Para un entorno aislado, `Importacion:BaseDatos` y `ConnectionStrings:MatriculaAtlas` permiten sustituir el destino y la conexión. La revisión del libro puede detectar incidencias sin conexión. Para habilitar la confirmación se requiere completar la conciliación con MongoDB. El guardado utiliza transacciones.

## CA-01-09 · Reporte de incidencias por Excel

Después de validar, el operador puede consultar y descargar en CSV las mismas incidencias del lote activo, incluidos los avisos. Cada entrada indica fila, columna, causa y cómo corregirla. Las incidencias del libro o del destino indican su alcance. El reporte caduca con el lote y solo se consulta desde su sesión. P-130 continúa pendiente.

## CA-01-10 · Confirmación en Atlas

El destino institucional es `uttt_mixto_vs`. Un libro con errores bloqueantes termina en «Requiere corrección». Un libro válido pasa por la conciliación con el destino y presenta el plan al operador. Al confirmar, el adaptador de Infrastructure escribe las altas y el acuse del periodo en una transacción con confirmación por mayoría. Repetir la confirmación devuelve el folio existente.

Para comprobar una carga institucional, consultar en esa base el acuse de `control_cargas_matricula` correspondiente a la huella y el periodo, contrastar el folio y los conteos por colección con el plan confirmado y verificar las matrículas del lote mediante una lectura independiente. Los conteos globales de la base por sí solos no acreditan una carga concreta. P-130 sigue pendiente.