# CU-06 · Configuración y comprobaciones de seguridad

**Situación al 13 de diciembre de 2026.** La ruta inicial sigue siendo `Home/Index`. Los enlaces «Iniciar sesión» y «Crear cuenta» abren `/Cuenta/Login` y `/Cuenta/Registro`. Los controles de autenticación de CU-06 se pueden probar sin condicionar el acceso a Panorama, Bachilleratos o Importar matrícula. Esto implica que las rutas académicas continúan accesibles sin sesión. No publicar esos datos en una red abierta durante la evaluación.

## 1. Configurar las cuentas sin exigir login

El host enlaza opciones desde la configuración de .NET. Usar User Secrets del proyecto MVC para desarrollo y el gestor de secretos del despliegue para producción. No guardar valores sensibles en archivos versionados, mensajes, trazas ni en el historial de terminal.

| Variable de entorno | Finalidad |
| --- | --- |
| `Seguridad__ExigirAcceso` | Mantener ausente o `false` durante la evaluación. El interruptor obligatorio solo debe cambiarse tras decisión institucional y prueba del administrador. |
| `ConnectionStrings__SeguridadAtlas` | URI técnica propia de la aplicación en Atlas con TLS y permisos de la [matriz CU-06](CU-06-seguridad-usuarios.md). No emplear la identidad de despliegue ni la de matrícula para la operación habitual. |
| `Seguridad__BaseDatos` | Valor predeterminado `sammvs_seguridad`. Los nombres con prefijo `sammvs_test_` están reservados a pruebas aisladas. |
| `Seguridad__Dominios__0`, `Seguridad__Dominios__1` | Dominios institucionales autorizados, uno por posición, sin arroba. No se aceptan coincidencias parciales. |
| `Seguridad__Origen` | URL pública HTTPS de la aplicación para construir el enlace, sin consulta, fragmento ni credenciales. |
| `Seguridad__Correo__Host`, `Seguridad__Correo__Puerto` | Servidor de correo y puerto. 587 con STARTTLS por defecto o 465 con TLS implícito. |
| `Seguridad__Correo__Usuario`, `Seguridad__Correo__Clave`, `Seguridad__Correo__Remitente` | Credenciales SMTP y dirección emisora autorizada. |
| `Seguridad__Claves__Directorio`, `Seguridad__Claves__Aplicacion` | En varias instancias, carpeta absoluta persistente compartida con permisos restringidos y nombre estable propio del entorno. |
| `Seguridad__Claves__Certificado`, `Seguridad__Claves__Contrasena` | Archivo PFX de protección de claves con clave privada y contraseña suministrada externamente. En desarrollo individual se utiliza el proveedor de Data Protection del host si se omiten certificado y directorio. |

Con solo la conexión, las cuentas existentes pueden autenticarse y los avisos quedan en el buzón. Para registrar y despachar correos también deben estar definidos el origen, los dominios y SMTP. Reiniciar el host tras actualizar configuración. Si falta la conexión, las vistas muestran un aviso y no aceptan credenciales válidas ni persisten datos. El modo protegido rechaza el arranque con parámetros obligatorios ausentes.

El límite por cuenta está en Atlas. Los límites adicionales por IP son de 20 envíos de login, cinco registros y tres acciones de verificación o reenvío por minuto por proceso. En varios servidores, coordinar también los límites desde el perímetro. Configurar la IP real únicamente mediante proxies de confianza. Excluir las consultas de URL de los logs de proxies y trazas externas, especialmente en la verificación del correo. Exigir HTTPS en el ingreso y restringir el acceso directo al host.

## 2. Aprovisionamiento y primer administrador

1. La migración ya se ejecutó en el destino institucional. Para reproducirla en un nuevo entorno autorizado, definir solo en el proceso de despliegue `ConnectionStrings__DespliegueSeguridad` con la credencial temporal y ejecutar desde la raíz `dotnet run --project Analisis.Academico --no-launch-profile -- --seguridad-migrar`. Retirar la credencial después del proceso. El comando verifica dos veces el esquema y termina sin iniciar el servidor web.
2. Configurar la identidad de ejecución con acceso restringido a la base de seguridad. Validar que no pueda eliminar colecciones, cambiar validadores o consultar datos académicos. Comprobar también que la identidad académica no tenga permisos sobre usuarios. Los roles de Atlas son independientes de los roles de SAMMVS.
3. Con el registro y el correo habilitados, solicitar la primera cuenta y confirmar su dirección. TI verifica la identidad y obtiene el campo `_id` de la cuenta pendiente verificada mediante una proyección sin hash ni foto.
4. Definir `SAMMVS_ADMIN_ID` en el proceso autorizado y ejecutar `dotnet run --project Analisis.Academico --no-launch-profile -- --primer-administrador` con la conexión de seguridad. Retirar esa variable al finalizar. Solo se promueve una cuenta verificada cuando no existe administrador activo. El comando no crea una contraseña. Una segunda ejecución debe rechazarse.
5. Comprobar login, acceso a `/Usuarios/Pendientes`, aprobación, suspensión y cierre de sesión. Para cada aprobación revisar el correo y el rol antes de marcar la confirmación. La aplicación evita suspender al último administrador. Mantener el modo opcional mientras se evalúa su adopción.

## 3. Operación y recuperación

- Revisar la bitácora y los eventos de `avisos_seguridad` con proyecciones mínimas. Los reintentos se difieren 1, 2, 4 y 8 minutos. Tras cinco fallos se marca el aviso como Fallido. Vigilar ese estado en la supervisión de TI. Un envío externo y su confirmación en la base no son una operación atómica. El mensaje conserva su identificador en los reintentos.
- Las verificaciones caducan en 24 horas. Solicitar un nuevo enlace después de dos minutos invalida el anterior. No reenviar enlaces desde registros de diagnóstico.
- Para rotar la identidad de Atlas, provisionar el reemplazo con el mismo alcance, actualizar el secreto de ejecución, reiniciar, comprobar conectividad y retirar la identidad antigua. Conservar el material de protección necesario para descifrar claves previas al rotar el certificado o planificar una nueva autenticación y nuevos enlaces.
- Los problemas de conexión se traducen en 503. Revisar configuración, DNS, TLS, reloj y reglas de red. Correlacionar con la solicitud del host sin registrar secretos. El modo opcional no sustituye a los controles perimetrales de la institución.

## 4. Evidencias

| Criterios | Resultado |
| --- | --- |
| CA-06-01 a 05 | Pruebas automatizadas con formulario vacío, dominio inválido, confirmación distinta, duplicados, JPEG/PNG, formato IdentityV3 y consumo único de verificación. |
| CA-06-06 a 09 | Reloj controlado y dos adaptadores sobre réplica MongoDB local. Cinco fallos concurrentes y otro durante el bloqueo, plazo exacto y recuperación del aviso al simular fallo del remitente. |
| CA-06-10 a 13 | Host MVC con HTTPS simulado, cookies, retorno externo rechazado, permisos de Consulta y Administrador, suspensión, salida, antifalsificación y validación de esquema. Inicio público verificado con el modo opcional. |
| CA-06-14 | Edge a 360 y 1440 px. Enlace de Panorama, login, validación, previsualización y retiro de foto, tema oscuro y registro sin JavaScript. |
| CA-06-15 | Compilación Release y 46 pruebas superadas sin omisiones con `SAMMVS_TEST_MONGO` limitado a la réplica local. Verificación de formato de fuentes nuevas y generación XML de compilación. |

Atlas institucional quedó con cero cuentas, cero avisos, cero eventos de auditoría y un único documento de control. La ejecución de pruebas utiliza datos sintéticos. No se probó entrega SMTP institucional, configuración final de privilegios técnicos, continuidad entre servidores desplegados ni lectura con tecnología asistiva. La aceptación operativa sigue pendiente de TI.

Pruebas reproducibles con una réplica desechable y sin apuntar a Atlas institucional. Ejecutar `dotnet test Analisis.Academico.sln -c Release -m:1` y consultar [SeguridadTests](../../Panorama.Tests/SeguridadTests.cs). La suite utiliza bases con nombres aleatorios y elimina exclusivamente sus bases de prueba.
