namespace ASO.Desktop.Services;

/// <summary>
/// Catalogo de los permisos que existen, en formato "Modulo.Accion".
///
/// Los comandos los piden por cadena, y <c>CrudViewModelBase</c> arma tres por submodulo
/// interpolando <c>ModuloPermiso</c>. Tener el catalogo escrito en un solo sitio es lo que
/// permite revisar la matriz de un vistazo y detectar un permiso huerfano.
///
/// Los permisos de navegacion llevan el prefijo <c>Ver.</c> y su sufijo es la clave del
/// submodulo en <c>Navigation/ModuloCatalogo.cs</c>, para que no puedan desincronizarse.
/// </summary>
public static class Permisos
{
    public const string PrefijoVer = "Ver.";

    /// <summary>Permiso de navegacion de una clave de modulo o submodulo.</summary>
    public static string Ver(string clave) => PrefijoVer + clave;

    public static class Remesas
    {
        public const string Crear = "Remesas.Crear";
        public const string Editar = "Remesas.Editar";
        public const string Eliminar = "Remesas.Eliminar";
        public const string Confirmar = "Remesas.Confirmar";
        public const string Anular = "Remesas.Anular";
        public const string Recepcion = "Remesas.Recepcion";
        public const string RegularizarOdometro = "Remesas.RegularizarOdometro";
    }

    public static class Seguimiento
    {
        public const string AgregarNota = "Seguimiento.AgregarNota";
    }

    public static class Fincas
    {
        public const string Crear = "Fincas.Crear";
        public const string Editar = "Fincas.Editar";
        public const string Eliminar = "Fincas.Eliminar";
    }

    public static class Flota
    {
        public const string Crear = "Flota.Crear";
        public const string Editar = "Flota.Editar";
        public const string CambiarEstado = "Flota.CambiarEstado";
    }

    public static class Mantenimiento
    {
        public const string Registrar = "Mantenimiento.Registrar";
    }

    public static class Telemetria
    {
        public const string RegistrarLectura = "Telemetria.RegistrarLectura";
    }

    public static class Inventario
    {
        public const string Crear = "Inventario.Crear";
        public const string Editar = "Inventario.Editar";
        public const string Eliminar = "Inventario.Eliminar";
        public const string RegistrarSalida = "Inventario.RegistrarSalida";
        public const string ConfirmarSalida = "Inventario.ConfirmarSalida";
        public const string AnularSalida = "Inventario.AnularSalida";

        /// <summary>Borrar una salida en borrador. Antes compartia cadena con Eliminar
        /// (borrar el articulo del catalogo), que son cosas muy distintas.</summary>
        public const string EliminarSalida = "Inventario.EliminarSalida";

        public const string OverrideStock = "Inventario.OverrideStock";
    }

    public static class Combustible
    {
        public const string Crear = "Combustible.Crear";
        public const string Editar = "Combustible.Editar";
        public const string Eliminar = "Combustible.Eliminar";
        public const string Confirmar = "Combustible.Confirmar";
        public const string Anular = "Combustible.Anular";
        public const string Recargar = "Combustible.Recargar";
    }

    /// <summary>Catálogo de lubricantes (Marca + Tipo + Grado), pestaña de Inventario ·
    /// Combustible. Maestro simple, sin máquina de estados — mismo trato que Proveedores: el
    /// remesero no administra catálogos maestros, solo los ve.</summary>
    public static class Lubricantes
    {
        public const string Crear = "Lubricantes.Crear";
        public const string Editar = "Lubricantes.Editar";
        public const string Eliminar = "Lubricantes.Eliminar";
    }

    /// <summary>Primer eslabón del flujo de compras: identificar cuánto hace falta.</summary>
    public static class Requisicion
    {
        public const string Crear = "Requisicion.Crear";
        public const string Editar = "Requisicion.Editar";
        public const string Eliminar = "Requisicion.Eliminar";
        public const string Enviar = "Requisicion.Enviar";
        public const string Anular = "Requisicion.Anular";
    }

    /// <summary>Comparar proveedores y autorizar el gasto, a partir de una requisición enviada.</summary>
    public static class OrdenCompra
    {
        public const string Crear = "OrdenCompra.Crear";
        public const string Editar = "OrdenCompra.Editar";
        public const string Eliminar = "OrdenCompra.Eliminar";
        public const string Aprobar = "OrdenCompra.Aprobar";
        public const string Anular = "OrdenCompra.Anular";
    }

    /// <summary>Recepción de la mercancía de una orden de compra aprobada: mueve inventario
    /// real. Crear se dispara desde la fila de la orden de compra ("Registrar recepción"), no
    /// con un botón "Nueva…" — mismo criterio que OrdenCompra.Crear.</summary>
    public static class RecepcionMercancia
    {
        public const string Crear = "RecepcionMercancia.Crear";
        public const string Editar = "RecepcionMercancia.Editar";
        public const string Eliminar = "RecepcionMercancia.Eliminar";
        public const string Confirmar = "RecepcionMercancia.Confirmar";
        public const string Anular = "RecepcionMercancia.Anular";
    }

    public static class Empleados
    {
        public const string Crear = "Empleados.Crear";
        public const string Editar = "Empleados.Editar";
        public const string Eliminar = "Empleados.Eliminar";
    }

    /// <summary>Padron de campo, separado de Empleados: son dos padrones distintos.</summary>
    public static class PersonalCampo
    {
        public const string Crear = "PersonalCampo.Crear";
        public const string Editar = "PersonalCampo.Editar";
        public const string Eliminar = "PersonalCampo.Eliminar";
    }

    public static class Horarios
    {
        public const string Crear = "Horarios.Crear";
        public const string Editar = "Horarios.Editar";
        public const string Eliminar = "Horarios.Eliminar";
        public const string RegistrarSalida = "Horarios.RegistrarSalida";
    }

    public static class Nomina
    {
        public const string Crear = "Nomina.Crear";
        public const string Editar = "Nomina.Editar";
        public const string Eliminar = "Nomina.Eliminar";
        public const string Generar = "Nomina.Generar";
        public const string EditarLineas = "Nomina.EditarLineas";
        public const string Cerrar = "Nomina.Cerrar";
        public const string Pagar = "Nomina.Pagar";
        public const string Anular = "Nomina.Anular";
    }

    /// <summary>Facturas al ingenio. Antes compartia cadena con proveedores y sus facturas.</summary>
    public static class FacturasCliente
    {
        public const string Crear = "FacturasCliente.Crear";
        public const string Editar = "FacturasCliente.Editar";
        public const string Eliminar = "FacturasCliente.Eliminar";
    }

    public static class Proveedores
    {
        public const string Crear = "Proveedores.Crear";
        public const string Editar = "Proveedores.Editar";
        public const string Eliminar = "Proveedores.Eliminar";
    }

    public static class FacturasProveedor
    {
        public const string Crear = "FacturasProveedor.Crear";
        public const string Editar = "FacturasProveedor.Editar";
        public const string Eliminar = "FacturasProveedor.Eliminar";
    }

    public static class Finanzas
    {
        public const string Facturar = "Finanzas.Facturar";
        public const string RegistrarCobro = "Finanzas.RegistrarCobro";
        public const string Pagar = "Finanzas.Pagar";
        public const string Anular = "Finanzas.Anular";
    }

    /// <summary>
    /// El libro de banco: los movimientos que se teclean a mano. Los que nacen de un cobro o un
    /// pago no piden permiso propio — ya los guarda <see cref="Finanzas.RegistrarCobro"/>,
    /// <see cref="Finanzas.Pagar"/> y <see cref="Nomina.Pagar"/>, y exigir otro más dejaría
    /// pagar la factura sin que el dinero apareciera en el libro.
    /// </summary>
    public static class Banco
    {
        public const string Crear = "Banco.Crear";
        public const string Editar = "Banco.Editar";
        public const string Eliminar = "Banco.Eliminar";
        public const string Conciliar = "Banco.Conciliar";
        public const string Anular = "Banco.Anular";
        public const string Transferir = "Banco.Transferir";
    }

    /// <summary>
    /// El catálogo de cuentas del centro. Se llama "CuentasBancarias" y no "Cuentas" para no
    /// chocar con el vocabulario de Cuentas por Cobrar y por Pagar: es la misma clase de
    /// colisión que obligó a separar FacturasCliente, FacturasProveedor y Proveedores.
    /// </summary>
    public static class CuentasBancarias
    {
        public const string Crear = "CuentasBancarias.Crear";
        public const string Editar = "CuentasBancarias.Editar";
        public const string Eliminar = "CuentasBancarias.Eliminar";
    }

    public static class Tarifas
    {
        public const string Crear = "Tarifas.Crear";
        public const string Editar = "Tarifas.Editar";
        public const string Eliminar = "Tarifas.Eliminar";
    }

    public static class Peticiones
    {
        public const string Solicitar = "Peticiones.Solicitar";
        public const string Resolver = "Peticiones.Resolver";
    }

    /// <summary>
    /// Los datos del propio nucleo (nombre, codigo interno y C.O.D). No hay padron ni alta:
    /// el nucleo nace en el primer arranque y aqui solo se corrigen sus datos.
    /// </summary>
    public static class Nucleo
    {
        public const string Editar = "Nucleo.Editar";
    }

    /// <summary>
    /// El catálogo de temporadas de cosecha. No hay <c>Eliminar</c> a propósito: con documentos
    /// asociados dejaría filas huérfanas, y para corregir un dato mal cargado alcanza con
    /// <see cref="Editar"/>.
    /// </summary>
    public static class Zafra
    {
        public const string Crear = "Zafra.Crear";
        public const string Editar = "Zafra.Editar";
        public const string Cerrar = "Zafra.Cerrar";
        public const string Reabrir = "Zafra.Reabrir";
    }

    /// <summary>
    /// La pantalla de Configuracion no pide permiso para entrar: el tema, la escala y la
    /// propia contrasenna son de quien esta sentado delante. Lo que si lo pide es tocar los
    /// ajustes que cambian como se comporta la aplicacion para todos los que la usan en esa
    /// maquina — hoy, el umbral de alerta de consumo. Sin esta separacion, un remesero podria
    /// subir el umbral y apagarse sus propias alertas.
    /// </summary>
    public static class Configuracion
    {
        public const string Preferencias = "Configuracion.Preferencias";
    }

    public static class Usuarios
    {
        public const string Crear = "Usuarios.Crear";
        public const string Editar = "Usuarios.Editar";
        public const string Eliminar = "Usuarios.Eliminar";

        /// <summary>
        /// Repartir el rol Desarrollador, que es el que lo puede todo. Va aparte de
        /// <see cref="Crear"/> para que un administrador de núcleo no se fabrique un usuario
        /// con más alcance del que él mismo tiene.
        /// </summary>
        public const string CrearDesarrollador = "Usuarios.CrearDesarrollador";
    }
}
