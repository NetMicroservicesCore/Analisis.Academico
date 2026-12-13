# CU-06 · Registro, inicio de sesión y autorización en SAMMVS

**REQ-06 · Implementado en modo opcional · 13 de diciembre de 2026**

**Objetivo.** El personal institucional puede solicitar una cuenta con fotografía, identificarse y acceder únicamente a las operaciones permitidas. El quinto intento fallido consecutivo bloquea nuevos inicios de sesión durante diez minutos y genera un aviso.

**Actores.** Solicitante, titular de cuenta, administrador de cuentas y responsable de infraestructura. El módulo Seguridad es dueño de las cuentas. Una matrícula académica, un usuario de SAMMVS y una credencial técnica de Atlas representan identidades independientes.

**Decisión vigente de acceso.** Por instrucción del solicitante se conserva Panorama como inicio. Con `Seguridad:ExigirAcceso` ausente o en falso, CU-00 a CU-05 conservan su acceso anterior. La matriz académica y la exigencia global de sesión descritas más adelante solo aplican en modo protegido. La administración, foto y salida sí exigen sesión en ambos modos. La migración Seguridad_001 con el [validador de usuarios](CU-06-usuarios.validator.json) se aplicó en Atlas. Ver [configuración, resultados y límites de verificación](CU-06-operacion.md).

## 1. Decisiones funcionales

| Tema | Propuesta y motivo |
| --- | --- |
| Alta | Registro público con correo institucional verificado y aprobación administrativa antes del acceso a datos académicos. La solicitud por sí sola no concede acceso. |
| Foto | Opcional, con iniciales como alternativa accesible. El titular puede verla tras iniciar sesión. |
| Identificador | Inicio de sesión por nombre de usuario. Correo único para verificación y avisos. |
| Bloqueo | Cinco fallos consecutivos por cuenta en todas las instancias, sin ventana móvil. Bloqueo fijo de diez minutos. El límite es independiente de la dirección IP. |
| Aviso | Mensaje inmediato en pantalla y aviso privado de bloqueo por correo verificado. Evitar revelar a terceros si un usuario existe. |
| Sesión | Cookie de sesión de MVC, 30 minutos de inactividad y límite absoluto de ocho horas. |
| Alcance futuro | Recuperación de contraseña, MFA, edición de perfil y federación quedan para requisitos separados. Evaluar MFA para funciones privilegiadas antes de producción. |

**Pendientes de decisión.** Dirección y TI deben confirmar dominios de correo permitidos, proveedor de envío, aprobación, responsables de cada rol, obligatoriedad de foto y plazos de conservación. Estas propuestas permiten estimar y probar el flujo. Los cinco fallos y diez minutos son requisitos fijos.

## 2. Arquitectura existente y límites

Seguir [AGENTS](AGENTS.md), [orquestador](orchestrator.md), [arquitectura](architecture.md), [dominio](domain.md) y [persistencia](data-skills.md). Mantener un único despliegue ASP.NET Core MVC sobre `net9.0`, C#, Razor, inyección de dependencias y llamadas en proceso. Conservar la solución, los proyectos y sus referencias. Evitar microservicios, endpoints de API nuevos, EF Core y bases relacionales para este flujo.

| Ubicación propuesta | Responsabilidad y contratos |
| --- | --- |
| `Panorama.Domain/Seguridad` | `CuentaUsuario`, `EstadoCuenta`, `Rol`, `PoliticaAcceso`. Validar invariantes, determinar bloqueo y calcular transiciones con tiempo explícito. Sin MVC, BSON ni dependencias de infraestructura. |
| `Panorama.Application/Seguridad` | `RegistrarUsuario`, `VerificarCorreo`, `ResolverSolicitud`, `AutenticarUsuario`, `ValidarSesion`, `ObtenerFoto` y `DespacharAvisos`. Orquestar puertos, autorización de operaciones sensibles, cancelación y resultados tipados. Usar `TimeProvider` para pruebas. |
| Puertos de Application | `IRepositorioUsuarios`, `IProtectorContrasenas`, `IProcesadorFoto`, `IProtectorVerificacion`, `IBuzonSeguridad`, `IEmisorCorreo`. Exponer tipos propios, streams limitados y DTO mínimos. Evitar `IFormFile`, `HttpContext`, BSON e IQueryable. |
| `Panorama.Infrastructure/Seguridad` | Adaptadores de MongoDB.Driver, procesamiento seguro de imagen, correo y persistencia de avisos. Versionar el aprovisionamiento en este módulo. |
| `Analisis.Academico` | Controladores `CuentaController` y `UsuariosController`, modelos de entrada explícitos, vistas Razor, cookie, políticas, adaptadores del framework para hash y protección de tokens, tarea de envío en segundo plano y extensiones. |
| `Panorama.Tests` | Pruebas de dominio, aplicación, MVC con `HostPruebas`, réplica MongoDB aislada y recorridos de navegador. |

### Composición mínima

El host conserva su orden actual. Registrar una llamada después de `AddControllersWithViews` y otra entre `UseRouting` y el mapeo de endpoints. Los siguientes fragmentos ilustran el contrato de integración.

```csharp
// Program.cs · registro de dependencias antes de Build.
builder.Services.AddSeguridadAcademica(builder.Configuration);

// Program.cs · canalización después de UseRouting y antes de MapStaticAssets.
app.UseSeguridadAcademica();
```

- `Extensions/SeguridadServiceCollectionExtensions.cs` define `AddSeguridadAcademica`. Validar opciones al iniciar, registrar los casos de uso scoped, el reloj, el hasher, la protección de datos, antifalsificación, límites de solicitudes, correo y el servicio de avisos. Invocar `AddPersistenciaSeguridadAtlas` de Infrastructure con cliente dedicado singleton y adaptadores sin estado compartido mutable.
- `AddAutenticacionAcademica` configura `AddAuthentication`, esquema predeterminado de cookies, rutas, duración, eventos y validación de sesión. `AddAutorizacionAcademica` registra `AddAuthorization`, políticas y autenticación obligatoria por defecto para MVC. Ambos son métodos de extensión invocados desde `AddSeguridadAcademica`.
- La clase `SeguridadApplicationBuilderExtensions` en `Extensions/SeguridadServiceCollectionExtensions.cs` define `UseSeguridadAcademica`. Ejecutar `UseAuthentication()`, `UseRateLimiter()` y `UseAuthorization()` en ese orden. Mantener HTTPS, HSTS y tratamiento de errores. Configurar proxies confiables antes de interpretar esquema e IP cuando corresponda.
- Mantener públicos únicamente los recursos estáticos de interfaz necesarios para el acceso mediante el mapeo de archivos estáticos existente y las acciones anónimas enumeradas. Nunca colocar fotos, secretos ni exportaciones en `wwwroot`. Evitar redirecciones circulares al cargar CSS, JS, tipografía, logotipo o página de error.

## 3. Pantallas, formularios y validación

Respetar [frontend](frontend.md), [diseño](ui-design.md) y la identidad de `Views/Shared/_PanoramaLayout.cshtml`. Usar una variante de acceso sin navegación académica para usuarios anónimos. Compartir logotipo SAMMVS, Roboto local, variables de colores, tema claro y oscuro, foco visible y tarjetas `surface panel`. Mantener las hojas de estilo de desarrollo y producción equivalentes.

- Login centrado en una tarjeta de hasta 460 px. Registro de hasta 820 px con datos personales, acceso y foto en dos columnas, una columna en móvil. Mostrar «Crear cuenta» y «Ya tengo cuenta · Iniciar sesión». Tras entrar, mostrar foto o iniciales, nombre y botón «Cerrar sesión» en el encabezado.
- Mostrar skeleton cards del mismo tamaño durante navegación y esperas reales. Usar `aria-busy`, estado anunciado, esqueletos con `aria-hidden`, movimiento reducido y restauración al volver con el historial. Evitar retrasos artificiales. Mantener el formulario funcional sin JavaScript.
- Etiquetas persistentes, instrucciones asociadas, resumen de errores y mensaje junto a cada campo con `asp-validation-for`, `aria-invalid` y foco en el primer error. Validar en cliente y servidor. Evitar doble envío sin deshabilitar los valores a enviar. Mantener valores seguros tras errores y vaciar contraseñas y archivo. Nunca reenviar secretos desde ModelState al HTML.
- La validación del servidor rechaza campos requeridos ausentes, nulos, vacíos o formados solo por espacios. Limitar longitud antes de procesar. Normalizar texto personal con Unicode NFC y recorte exterior. Comparar identidades mediante normalización estable independiente de la configuración regional. No modificar la contraseña.

| Campo de registro | Obligatorio | Validación propuesta |
| --- | --- | --- |
| Nombre o nombres | Sí | 1–100 caracteres, letras Unicode, marcas, espacios, guion o apóstrofo. Requerir alguna letra. |
| Primer apellido | Sí | 1–80, mismas reglas. |
| Segundo apellido | No | Hasta 80. Vacío se convierte en null. |
| Usuario | Sí | 4–32 caracteres ASCII, primero alfanumérico, resto letras, números, punto, guion o guion bajo. Recortar extremos y usar mayúsculas invariantes como clave única. |
| Correo institucional | Sí | Una dirección válida de hasta 254 caracteres, sin controles ni nombre de presentación. Comparar dominio completo contra lista institucional. Unicidad sin distinguir mayúsculas según política institucional. |
| Contraseña | Sí | 15–128 caracteres Unicode, permitir frases, espacios internos, pegado y gestores. Rechazar claves comunes o comprometidas mediante lista local. No recortar, truncar ni imponer composición arbitraria. |
| Confirmación | Sí | Coincidencia exacta. Solo durante la validación. |
| Fotografía | No | Una imagen JPEG o PNG hasta 2 MiB. Permitir seleccionar, previsualizar y quitar antes del envío. Si se adjunta un archivo vacío o inválido, detener el registro. |

**Login.** Requerir usuario y contraseña. Aplicar formato del identificador y límites de entrada. No repetir las pruebas de fortaleza del registro al autenticar. Usar `autocomplete="username"`, `current-password` y `new-password` según el formulario. Botón accesible de mostrar u ocultar contraseña. No solicitar rol, estado, matrícula, CURP, domicilio, teléfono o datos académicos para el alta.

**Tratamiento de foto.** Usar `multipart/form-data`, límite de petición de 3 MiB y lectura limitada del archivo. Validar firma, formato real y decodificación, además de extensión y MIME. Rechazar SVG, animaciones, archivos corruptos, dimensiones mayores de 4096 por lado o más de 12 megapíxeles antes de decodificar completamente. Corregir orientación, generar miniatura JPEG de hasta 256 × 256 y 128 KiB, quitar metadatos y descartar original y nombre. Guardar solo la miniatura binaria. Responder a la solicitud de foto propia con tipo fijo, `nosniff`, caché privada sin almacenamiento y alternativa de iniciales. No cargar fotos en la consulta de login.

## 4. Rutas MVC y flujo de alta

| Ruta | Acceso y resultado |
| --- | --- |
| GET y POST `/Cuenta/Registro` | Anónimo. Presentar formulario y registrar solicitud pendiente. |
| GET y POST `/Cuenta/Verificar` | Anónimo con token. GET presenta confirmación, POST consume el token. |
| GET `/Cuenta/SolicitudRecibida` | Anónimo. Mostrar instrucciones neutras sin identificadores. |
| GET y POST `/Cuenta/Login` | Anónimo. Validar credenciales y permitir únicamente un destino local autorizado. |
| POST `/Cuenta/Salir` | Autenticado. Cerrar la sesión actual y regresar a login. |
| GET `/Cuenta/Foto` | Autenticado. Resolver el titular con el identificador de la cookie. |
| GET `/Cuenta/AccesoDenegado` | Respuesta 403 sin datos internos. Evitar redirigir de nuevo a la misma acción. |
| GET `/Usuarios/Pendientes` y POST `/Usuarios/Aprobar`, `/Usuarios/Suspender` | Política AdministrarUsuarios. Listado paginado de diez, confirmación explícita, versión y auditoría. |

1. Validar antifalsificación en todos los POST, incluidos login, registro, verificación y salida. Aplicar límites de frecuencia antes del trabajo costoso. Ignorar campos adicionales mediante modelos de entrada cerrados. Usar GET de solo lectura y Post/Redirect/Get tras escrituras satisfactorias.
2. Validar todos los campos, procesar la foto y generar el hash. Crear cuenta `Pendiente`, rol `Consulta`, cero fallos y fechas UTC. Insertar cuenta y evento de verificación en una transacción. Si falla una operación, revertir ambas. Los índices únicos resuelven registros concurrentes.
3. Devolver el mismo mensaje para solicitudes nuevas o duplicadas válidas en formato. «Si la solicitud procede, recibirás instrucciones en tu correo institucional». Evitar indicar cuál dato existe. Un reenvío no reemplaza credenciales, foto o permisos. Registrar la causa técnica de manera restringida.
4. Enviar vínculo HTTPS sobre origen institucional configurado, con token protegido de propósito exclusivo, ID, correo normalizado, versión de seguridad y vigencia de 24 horas. Evitar registrar URL y token. Aplicar `Referrer-Policy: no-referrer`. Verificar caducidad y consumir una sola vez mediante actualización condicional de `correoVerificadoUtc`. El enlace vencido permite solicitar reenvío limitado mediante POST `/Cuenta/ReenviarVerificacion` anónimo con respuesta neutra. Invalidar el anterior al reemitir.
5. El administrador valida la solicitud y el rol permitido en servidor. Solo se activa una cuenta pendiente con correo verificado. No iniciar sesión automáticamente. Rechazar decisiones desactualizadas con 409 y evitar duplicar una aprobación repetida.
6. Aprovisionar el primer administrador mediante operación interna de despliegue auditada, de uso único y sin endpoint público. Promover exclusivamente una cuenta verificada e identificada explícitamente por TI cuando aún no exista administrador, serializando el proceso. No usar credenciales predeterminadas. Impedir suspender al último administrador activo incluso bajo concurrencia.

## 5. Contraseñas y autenticación

Usar `IPasswordHasher<TUsuario>` con `PasswordHasher<TUsuario>` de ASP.NET Core Identity en modo IdentityV3 detrás de `IProtectorContrasenas`. La persistencia propia usa MongoDB.Driver. Configurar explícitamente PBKDF2-HMAC-SHA512 con al menos 220 000 iteraciones y medir el costo en el entorno objetivo. Verificar formato, PRF y salt de 128 bits o más contra la versión del framework instalada. Conservar juntos versión, parámetros, salt aleatorio individual y subclave en el valor codificado `passwordHash`. Cada alta y actualización genera un salt nuevo, incluso para contraseñas idénticas.

- Usar `HashPassword` y `VerifyHashedPassword`. Procesar `SuccessRehashNeeded` únicamente tras verificación satisfactoria y persistir con control de versión. No construir algoritmos propios ni guardar contraseña reversible, confirmación, salt global o valores en logs.
- Para usuario inexistente realizar una verificación equivalente con hash ficticio válido. Reducir diferencias observables de respuesta en cuentas inválidas, pendientes, suspendidas o bloqueadas. Limitar solicitudes por IP y origen además del contador por cuenta. Separar límites de registro, login y reenvío, con 429 y espera indicada ante saturación.
- Referencias técnicas de [Microsoft sobre Identity y PasswordHasherOptions](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-9.0) y [OWASP sobre almacenamiento de contraseñas](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html).

### Regla de cinco intentos y diez minutos

| Estado o entrada | Transición obligatoria |
| --- | --- |
| Formulario inválido, antifalsificación incorrecta, petición limitada o error de servicio | No sumar fallos. No emitir cookie. |
| Cuenta inexistente, pendiente o suspendida | Denegar sin crear contador de cuenta ni cambiar estado. |
| Activa, fallos 1 a 4 | Incrementar uno por contraseña incorrecta. Sin bloqueo. |
| Quinto fallo consecutivo | Guardar 5 y `bloqueadaHastaUtc = ahoraUtc + 10 minutos`. Registrar un solo evento de aviso por bloqueo. |
| Antes del vencimiento | Denegar incluso con contraseña correcta. No incrementar, prolongar el plazo ni repetir avisos. |
| Desde el instante exacto de vencimiento | Tratar los fallos previos como cero, limpiar la fecha y procesar el intento. Una contraseña incorrecta deja un fallo. |
| Éxito antes del quinto fallo o al expirar el bloqueo | Poner fallos en cero, limpiar fecha, guardar último acceso UTC e iniciar sesión solo después de confirmar persistencia. |

**Ejemplo verificable.** Tras cuatro fallos, el quinto ocurre a las 14:03:20 UTC. A las 14:13:19.999 se rechaza incluso la clave correcta. A las 14:13:20 se admite una nueva evaluación. Un éxito tras cuatro fallos interrumpe la secuencia. El bloqueo temporal afecta nuevos accesos. Una suspensión administrativa invalida también las sesiones existentes.

**Consistencia.** Usar reloj UTC sincronizado y `version` de documento. Leer proyección mínima, verificar y actualizar con filtro por ID, estado y versión vigentes. Incrementar versión en cada escritura. Si hay conflicto, releer y reevaluar estado, hora y credenciales con reintentos acotados. Al agotarlos, devolver error temporal sin conceder acceso. Serializar el quinto fallo y su evento en la misma transacción con confirmación por mayoría. Usar ID de operación para reintentos internos y clave única del evento por cuenta y versión de transición. No volver a contar un intento por reintentar la confirmación. No guardar contadores en memoria del proceso, navegador ni sesión.

**Mensajes.** Mostrar junto al formulario «Después de 5 intentos fallidos, la cuenta se bloquea durante 10 minutos». En cada rechazo por credenciales o estado usar el mismo mensaje y estado HTTP «No pudimos iniciar sesión. Revisa tus datos. Si alcanzaste 5 intentos fallidos, espera 10 minutos desde el último fallo permitido». Enviar al titular verificado al producirse el bloqueo «Tu acceso a SAMMVS se bloqueó durante 10 minutos tras cinco intentos fallidos. Podrás volver a intentarlo a las {hora y zona}. Si no reconoces estos intentos, contacta a soporte». Mostrar la hora de México central con zona explícita. No incluir contraseñas, enlaces de acceso ni información académica. Véase [OWASP sobre autenticación y mensajes de error](https://cheatsheetseries.owasp.org/cheatsheets/Authentication_Cheat_Sheet.html).

**Entrega de avisos.** Una tarea hospedada reclama eventos mediante actualización atómica y arrendamiento con vencimiento. Reintentar con espera creciente y límite de intentos. Registrar envío o fallo definitivo y alertar a operación. Usar clave idempotente con el proveedor cuando esté disponible. Si el aviso sale tras vencer el bloqueo, comunicarlo como evento pasado. Un proveedor caído no altera el bloqueo ni la hora de vencimiento.

## 6. Sesión y autorización

Aplicar [autenticación por cookies de ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/cookie?view=aspnetcore-9.0). Invocar `SignInAsync` al completar el login y `SignOutAsync` al salir. Emitir un ticket nuevo con ID estable, nombre de presentación, rol, versión de seguridad y hora de inicio original. Mantener fuera de claims el correo, foto, hash y permisos aportados por el navegador.

- Cookie `__Host-SAMMVS.Auth`, HTTPS obligatorio, `Secure`, `HttpOnly`, `SameSite=Lax`, ruta raíz, sin dominio ni persistencia entre sesiones. Renovación deslizante sin exceder el vencimiento absoluto original. Proteger también la cookie antifalsificación. Evitar guardar tokens en almacenamiento del navegador.
- En `ValidatePrincipal` comprobar existencia, estado activo, rol y `versionSeguridad` con proyección mínima. Rechazar el ticket ante cambios de rol, suspensión o cambio de credenciales. Incrementar esta versión en esas operaciones. La versión de concurrencia ordinaria y el contador de fallos no revocan sesiones legítimas. Ante Atlas inaccesible, impedir acceso y mostrar 503 con reintento.
- Compartir el anillo de claves de Data Protection cifrado entre réplicas del mismo entorno, con nombre de aplicación estable y controles de rotación. Separar desarrollo, pruebas y producción. No usar claves efímeras en producción.
- Aceptar `returnUrl` solo local validada con `Url.IsLocalUrl` y `LocalRedirect`. Por omisión dirigir a `Home/Index`. Un anónimo recibe el desafío de login. Un usuario autenticado sin permiso obtiene 403. No almacenar en caché páginas privadas. Tras salir, impedir la reutilización de lotes temporales de matrícula desde otra cuenta en el mismo navegador.

### Matriz de acceso propuesta

| Política | Roles autorizados | Alcance |
| --- | --- | --- |
| ConsultarAcademico | Consulta, Operador, Revisor, Administrador | Panorama y lecturas de Manager, Ranking, Academico-Familiar, Analítica y descarga agregada de CU-05. |
| ImportarMatricula | Operador, Administrador | Todas las acciones de MatriculaController. Vincular lote y descarga de incidencias al ID del operador además del mecanismo de sesión actual. |
| RevisarPlanteles | Revisor, Administrador | Escrituras de equivalencias de CU-03 y CU-05. Conservar el control adicional de clave existente y la visibilidad actual de CU-05. |
| AdministrarUsuarios | Administrador | Revisar altas, aprobar roles y suspender cuentas. Auditar actor, motivo y resultado. |

Exigir autenticación por defecto, limitar `AllowAnonymous` a las acciones públicas señaladas, recursos públicos de interfaz y `Home/Error` sin datos sensibles. Aplicar políticas en servidor incluso si una opción está oculta. Ajustar navegación Razor según permisos. Probar URLs directas, roles no reconocidos y descargas. No conceder permisos implícitos por el nombre del usuario.

## 7. MongoDB Atlas y estructura de almacenamiento

### Colección principal

Propuesta de despliegue en el clúster Atlas institucional, base lógica separada `sammvs_seguridad`, colección `usuarios`. Esta separación permite aislar credenciales de los procesos de importación y análisis de `uttt_mixto_vs`. Sin joins con alumnos ni autorización desde grupos académicos. El [validador MongoDB v1](CU-06-usuarios.validator.json) define campos obligatorios, tipos BSON, rangos, valores admitidos y consistencia de bloqueo. Usar `validationLevel: "strict"` y `validationAction: "error"`.

| Campos | Tipo y valor al crear |
| --- | --- |
| `_id`, `esquema` | ObjectId generado y entero 1. Nunca usar usuario, correo ni matrícula como ID. |
| `usuario`, `usuarioNormalizado`, `correo`, `correoNormalizado` | Cadenas originales validadas y claves de comparación calculadas en servidor. |
| `nombres`, `primerApellido`, `segundoApellido`, `foto` | Texto, texto, texto o null, binData JPEG o null. |
| `passwordHash` | Cadena codificada del hasher. Campo restringido a la verificación de credenciales. |
| `estado`, `rol`, `correoVerificadoUtc` | Pendiente, Consulta y null. La activación exige fecha de verificación. |
| `fallosConsecutivos`, `bloqueadaHastaUtc` | Int32 cero y null. Con cinco fallos se exige fecha. Nunca usar TTL sobre usuarios para desbloquear. |
| `creadaUtc`, `actualizadaUtc`, `ultimoAccesoUtc` | Fechas BSON en UTC, inicialmente ahora, ahora y null. |
| `version`, `versionSeguridad` | Int64 iniciados en cero. Concurrencia optimista y revocación de credenciales respectivamente. |

Serializar explícitamente los campos anulables aun cuando su valor sea null. Aplicar tamaño binario, normalización, coherencia de fechas, reglas de hash y permisos en el servidor además del validador. Rechazar campos adicionales. Evitar proyecciones completas en listados, verificación de sesión y auditoría.

### Aprovisionamiento versionado

Preparar en Infrastructure la migración `Seguridad_001`. Cargar el JSON anterior como documento BSON validador, crear la colección si falta y aplicar los siguientes índices mediante una identidad de despliegue. Contrato ilustrativo del script de aprovisionamiento para una base nueva, con `validadorUsuarios` leído del archivo.

```javascript
const seguridad = db.getSiblingDB("sammvs_seguridad");
seguridad.createCollection("usuarios", {
    validator: validadorUsuarios,
    validationLevel: "strict",
    validationAction: "error"
});
seguridad.usuarios.createIndexes([
    { key: { usuarioNormalizado: 1 }, name: "ux_usuario", unique: true },
    { key: { correoNormalizado: 1 }, name: "ux_correo", unique: true },
    { key: { estado: 1, creadaUtc: 1, _id: 1 }, name: "ix_solicitudes" }
]);
```

En una segunda ejecución, comprobar opciones, validador e índices por su definición. Si coinciden, finalizar sin escrituras. Ante discrepancias o duplicados, informar y detener el despliegue hasta una migración explícita. No borrar datos ni relajar validación al iniciar la web. Registrar versión aplicada, evidencia de índices y respaldo. Revertir primero el despliegue de aplicación a una versión compatible con los permisos y esquema vigentes. Evitar reabrir acceso anónimo durante una reversión.

### Colecciones auxiliares y atomicidad

| Colección | Estructura mínima e índices |
| --- | --- |
| `avisos_seguridad` | `_id` clave única por evento, `usuarioId` ObjectId, `tipo` Verificacion o Bloqueo, `version` Int64, `creadoUtc`, `venceUtc`, `estado`, `intentos`, `proximoIntentoUtc`, `reservaHastaUtc`, `enviadoUtc`, `codigoError` opcional. Índice por estado y próximo intento. Generar el token al enviar desde los datos vigentes sin guardarlo en claro. |
| `auditoria_seguridad` | `_id` ID de operación y evento, `fechaUtc`, `actorId` y `cuentaId` anulables, `evento`, `resultado`, `correlacion`. Índice por cuenta y fecha. Eventos de registro, verificación, decisión administrativa, acceso, bloqueo, salida y rechazo de permisos. Aplicar retención aprobada por TI. |

Validar también estas colecciones en la migración con tipos BSON, campos permitidos y estados cerrados. Para altas, activación, suspensión y bloqueo, confirmar cambio de estado, auditoría y avisos correspondientes en una misma transacción. No realizar envíos externos dentro de ella. Para proteger al último administrador, serializar decisiones administrativas usando un documento de control versionado en una colección técnica `control_seguridad` con `_id: "administradores"` y `version` Int64. La migración inicializa ese documento. Todas las promociones y suspensiones lo actualizan dentro de su transacción antes de comprobar el número de administradores activos. Reintentar conflictos de escritura de manera acotada.

### Identidades técnicas y conexión segura

Seguir las [recomendaciones de seguridad de MongoDB Atlas](https://www.mongodb.com/docs/atlas/architecture/current/security/). La aplicación se conecta con una identidad técnica de mínimo privilegio. Los usuarios de SAMMVS nunca se conectan directamente a Atlas.

| Identidad | Permisos propuestos |
| --- | --- |
| Aplicación de seguridad | Rol personalizado limitado a `find/insert/update` sobre usuarios y avisos, `find/update` en el documento de control y `insert` en auditoría. Sin administración de usuarios de Atlas, eliminación, DDL ni acceso a colecciones académicas. |
| Importación y analítica existentes | Mantener sus conexiones y restringir sus permisos a los recursos académicos necesarios. Comprobar que no puedan leer hashes ni fotos. |
| Despliegue | Crear colecciones, validadores e índices, inicializar control y comprobar configuración. Credencial distinta, temporal y excluida del proceso web. |
| Auditor autorizado | Lectura de eventos mínimos según conservación y permisos institucionales, sin acceso a credenciales. |

- Configurar `ConnectionStrings__SeguridadAtlas`, `Seguridad__BaseDatos`, dominios, URL pública, remitente, proveedor y ubicación de claves mediante opciones tipadas. Preferir identidad de carga de trabajo compatible con el entorno. Alternativa con SCRAM-SHA-256 y secreto rotado desde el gestor institucional. En desarrollo usar User Secrets. Nunca incluir URI real, credenciales o claves privadas en código, repositorio o mensajes.
- No reutilizar automáticamente la conexión de matrícula si falta la de seguridad. Validar configuración al arrancar y fallar de forma segura. Usar TLS con validación de certificado y nombre del servidor. Preferir red privada de Atlas y limitar las IP de salida autorizadas si se usa acceso público. Evitar reglas abiertas a Internet.
- Usar filtros tipados del driver y operadores definidos por la aplicación. No construir consultas desde JSON enviado en formularios. Configurar tiempos de espera, cancelación, lecturas del primario y escrituras críticas confirmadas por mayoría. No registrar valores de comandos MongoDB ni cuerpos de formularios.
- Excluir contraseña, hash, salt, tokens, fotos, cookies, conexión y direcciones de correo completas de logs, métricas, mensajes de error y trazas. Registrar códigos de evento e ID de correlación. Aplicar respaldos cifrados y ensayar recuperación en entorno aislado.

## 8. Documentación para Visual Studio

La implementación deberá incluir comentarios XML en español en cada tipo, constructor, propiedad, método, interfaz, extensión, adaptador, controlador y prueba nuevos. Documentar también los miembros privados y los cambios en métodos existentes. Usar `<summary>`, `<param>`, `<returns>`, `<exception>`, `<remarks>` y `<inheritdoc/>` según corresponda. Especificar nulabilidad, permisos, cancelación, escrituras, concurrencia y resultados esperados. Verificar IntelliSense y documentación XML de compilación sin silenciar advertencias globalmente.

Documentar cada función JavaScript con JSDoc. Usar comentarios Razor y CSS para las decisiones de accesibilidad y presentación. Incluir instrucciones de configuración sin valores reales, migración, alta inicial, rotación de claves y diagnóstico. Mantener estilo C# del proyecto, cuatro espacios, llaves en líneas separadas y referencias anulables activas.

## 9. Criterios de aceptación y pruebas

Seguir la [estrategia de pruebas](testing.md). Ejecutar con cuentas e imágenes sintéticas, reloj controlado, correo simulado y MongoDB de pruebas aislado. Cada fila identifica el resultado observable esperado.

| Criterio | Prueba prevista y resultado |
| --- | --- |
| CA-06-01 | MVC. Enviar registro y login con campos ausentes, vacíos y espacios. Mostrar errores por campo sin escrituras, credenciales reflejadas ni incremento de fallos. |
| CA-06-02 | Integración. Dos altas concurrentes con variantes de mayúsculas del usuario o correo dejan una cuenta pendiente y un aviso. Ningún dato suministrado altera rol o estado. |
| CA-06-03 | Imagen. Aceptar foto válida o ausencia, verificar tamaño y ausencia de metadatos. Rechazar contenido falso, animado o excesivo sin crear una cuenta parcial. Impedir consultar fotos ajenas. |
| CA-06-04 | Seguridad. Dos cuentas con igual contraseña tienen hashes y salts distintos. Comprobar formato, costo, verificación, rechazo de clave distinta y actualización segura del hash antiguo. |
| CA-06-05 | Integración. Token inválido, repetido o vencido no verifica. GET no consume token. Verificar correo sin aprobación no permite acceso. Aprobación válida habilita el rol aprobado. |
| CA-06-06 | Dominio. Fallos 1–4, éxito y nuevo fallo dejan contador 1. Validación nula, error de red y petición limitada no cuentan. |
| CA-06-07 | Dominio. Reproducir el ejemplo de las 14:03:20, probar el milisegundo previo y el límite exacto. Un sexto intento no prolonga el bloqueo. |
| CA-06-08 | Réplica. Enviar cinco fallos concurrentes desde dos instancias y un sexto durante el bloqueo. Resultado final de cinco fallos, un vencimiento y un evento. Repetir ante confirmación incierta. |
| CA-06-09 | Avisos. Verificar texto visible y correo con hora local. Simular proveedor caído, recuperar envío y comprobar que el plazo de bloqueo no cambie. Comparar respuestas externas de cuentas inexistentes, bloqueadas y suspendidas. |
| CA-06-10 | MVC. Verificar cookies, destino local, rechazo de retorno externo, expiraciones, revocación por suspensión y cierre de sesión. Abrir una sesión en una réplica y validarla en otra. |
| CA-06-11 | Autorización. Recorrer URL directa, navegación y descargas de CU-00 a CU-05 con cada rol, anónimo y cuenta suspendida. Comprobar aislamiento de lotes y protección del último administrador. |
| CA-06-12 | Seguridad. POST sin token devuelve 400. Comprobar limitación, 403, 409 y 503, ausencia de secretos en errores y trazas, y rechazo de manipulación de parámetros. |
| CA-06-13 | Persistencia. Aplicar migración dos veces. Verificar índices únicos, rechazo de campos extra, tipos y estados incompatibles. Probar mínimo privilegio y rollback sin datos parciales. |
| CA-06-14 | Navegador. Registro, login, foto, tema claro y oscuro, teclado, lector de pantalla, JavaScript deshabilitado, movimiento reducido, skeleton con demora real, reintento y anchos de 360 y 1440 px. |
| CA-06-15 | Revisión técnica. Comprobar dependencias por capa, extensiones, XML en IntelliSense, JSDoc, compilación, formato y regresión de navegación y pruebas existentes con identidades de prueba explícitas. |

## 10. Tareas y evidencia

| Tarea REQ-06 | Responsable | Dependencia | Criterios |
| --- | --- | --- | --- |
| T-06-01 Validar decisiones, perfiles y políticas | Dirección y TI | Ninguna | 01, 05, 09, 11 |
| T-06-02 Implementar dominio y contratos de Seguridad | Domain y Application | 01 | 02, 04–08 |
| T-06-03 Aprovisionar Atlas, índices, auditoría y concurrencia | Infrastructure y TI | 02 | 02, 05, 08, 13 |
| T-06-04 Implementar alta, foto, verificación y avisos | Application e Infrastructure | 02, 03 | 01–05, 09 |
| T-06-05 Integrar login, cookies, extensiones y políticas | MVC y Application | 02–04 | 06–12 |
| T-06-06 Construir vistas y navegación por permisos | MVC | 04, 05 | 01, 03, 09–12, 14 |
| T-06-07 Documentar, ejecutar pruebas y registrar evidencias | Desarrollo y QA | 01–06 | 01–15 |

Durante la implementación ejecutar `dotnet build Analisis.Academico.sln`, `dotnet test Analisis.Academico.sln` y `dotnet format Analisis.Academico.sln --verify-no-changes`. Registrar por criterio el entorno, comando o recorrido, resultado esperado y observado, capturas sin información personal y limitaciones. No cerrar el requisito mientras falte evidencia de las pruebas de seguridad y concurrencia.
