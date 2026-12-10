# Estrategia de pruebas

Las cuatro familias de pruebas forman parte del proyecto. Para cada requisito, registrar qué criterio cubre cada prueba y justificar los niveles que no aplican a ese cambio.

| Familia | Alcance | Evidencia esperada |
| --- | --- | --- |
| Unitaria | Domain y Application en aislamiento, con dobles para los puertos. Cubrir invariantes, límites y resultados de referencia. | Entrada, acción y resultado esperado determinista, sin red ni base de datos. |
| Integración | Ejecutar componentes reales juntos. Usar el host MVC de pruebas para rutas, enlace de modelos e inyección de dependencias. Para persistencia, usar una base aislada con el mismo proveedor previsto en producción. | Verificar el resultado del caso de uso, estado persistido, restricciones y rollback ante fallo según el criterio. |
| E2E | Recorrer en un navegador real el flujo MVC completo, desde la pantalla de entrada hasta el resultado visible. Preparar datos sintéticos y aislar cada ejecución. | Comprobar navegación, mensajes y resultado tras recargar. Conservar traza o captura en caso de fallo. |
| Seguridad | Verificar en servidor los permisos definidos, la protección antifalsificación y el tratamiento de entradas y datos sensibles. | Un usuario sin permiso recibe la respuesta prevista, un formulario protegido sin token se rechaza y el estado permanece íntegro. Comprobar que errores y registros preserven la confidencialidad. |

## Escalado horizontal

Antes de habilitar varias réplicas, ejecutar dos instancias con la configuración compartida prevista. Abrir un formulario en una, enviarlo a la otra y verificar que mantiene la identidad cuando corresponda, valida el token y permite leer el resultado desde ambas. Para escrituras concurrentes, comprobar el resultado acordado en el requisito.

## Registro de verificación

Por ejecución registrar REQ, criterio, familia, identificador de prueba, entorno, comando o recorrido, resultado esperado, resultado observado y evidencia. Un fallo queda abierto hasta su corrección y repetición satisfactoria. Una prueba pendiente de entorno se registra como pendiente. Los conjuntos de datos deben ser reproducibles y sintéticos.
