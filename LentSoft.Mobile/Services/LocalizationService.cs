using System.ComponentModel;

namespace LentSoft.Mobile.Services;

public class LocalizationService : ILocalizationService, INotifyPropertyChanged
{
    private static LocalizationService? _instance;
    public static LocalizationService Instance => _instance ??= new LocalizationService();

    private string _currentLanguage = "ES";
    public string CurrentLanguage => _currentLanguage;

    public event EventHandler? LanguageChanged;
    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => GetString(key);

    public LocalizationService()
    {
        _instance = this;
    }

    private readonly Dictionary<string, Dictionary<string, string>> _dictionary = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ES"] = new(StringComparer.OrdinalIgnoreCase)
        {
            // Tabs
            ["Tab_Inicio"] = "Inicio",
            ["Tab_Tienda"] = "Tienda",
            ["Tab_Facturas"] = "Facturas",
            ["Tab_Citas"] = "Citas",
            ["Tab_Perfil"] = "Perfil",

            // General / Error / Network
            ["ErrorTitle"] = "Error de conexión",
            ["Retry"] = "Reintentar",
            ["Close"] = "Cerrar",
            ["Accept"] = "Aceptar",
            ["Understood"] = "Entendido",
            ["Aviso"] = "Aviso",
            ["Error"] = "Error",
            ["Error_Timeout"] = "El servidor tardó demasiado en responder (más de 15 segundos). Intenta de nuevo.",
            ["Error_NoConnection"] = "No hay conexión con el servidor. Revisa tu internet e intenta de nuevo.",
            ["Error_Generic"] = "Ocurrió un error. Por favor intenta de nuevo.",

            // Login
            ["Login_Title"] = "Iniciar Sesión",
            ["Login_Subtitle"] = "Óptica · Tienda y clínica",
            ["Login_Welcome"] = "Bienvenido de nuevo",
            ["Login_Desc"] = "Ingresa a tu cuenta para gestionar tus citas, compras y fórmulas.",
            ["Login_Email"] = "Correo Electrónico",
            ["Login_EmailPlaceholder"] = "ejemplo@correo.com",
            ["Login_Password"] = "Contraseña",
            ["Login_PasswordPlaceholder"] = "Tu contraseña",
            ["Login_ForgotPass"] = "¿Olvidaste tu contraseña?",
            ["Login_Button"] = "Iniciar sesión",
            ["Login_NoAccount"] = "¿No tienes una cuenta?",
            ["Login_CreateAccount"] = "Crear cuenta",
            ["Login_RequiredFields"] = "Por favor ingresa tu correo y contraseña.",
            ["Login_Error"] = "Error al iniciar sesión.",
            ["Login_ForgotTitle"] = "Recuperar contraseña",
            ["Login_ForgotPrompt"] = "Ingresa tu correo electrónico para recibir el enlace de restablecimiento:",
            ["Login_ForgotSent"] = "Si el correo está registrado, recibirás un enlace de recuperación en breve.",
            ["Login_Send"] = "Enviar",
            ["Login_Cancel"] = "Cancelar",

            // Register
            ["Register_Title"] = "Crear Cuenta",
            ["Register_Subtitle"] = "Únete a LentSoft en pocos segundos",
            ["Register_Name"] = "Nombre",
            ["Register_LastName"] = "Apellido",
            ["Register_DocType"] = "Tipo Doc",
            ["Register_DocNumber"] = "Número de Documento",
            ["Register_Phone"] = "Teléfono",
            ["Register_Email"] = "Correo Electrónico",
            ["Register_Password"] = "Contraseña",
            ["Register_ConfirmPassword"] = "Confirmar Contraseña",
            ["Register_Button"] = "Crear cuenta",
            ["Register_AlreadyHaveAccount"] = "¿Ya tienes cuenta? Inicia sesión",
            ["Register_AllFieldsRequired"] = "Todos los campos son obligatorios.",
            ["Register_InvalidEmail"] = "Por favor ingresa un correo electrónico válido.",
            ["Register_InvalidPhone"] = "El número de teléfono debe contener entre 7 y 15 dígitos numéricos.",
            ["Register_PasswordMinLength"] = "La contraseña debe tener al menos 6 caracteres.",
            ["Register_PasswordMismatch"] = "Las contraseñas no coinciden.",
            ["Register_Error"] = "Error al registrar la cuenta.",

            // Inicio
            ["Inicio_GreetingDefault"] = "Hola, Usuario",
            ["Inicio_ProximaCita"] = "Próxima cita",
            ["Inicio_SinCitas"] = "No tienes citas agendadas",
            ["Inicio_AgendarConsulta"] = "Agendar consulta",
            ["Inicio_UltimaFactura"] = "Última factura",
            ["Inicio_SinFacturas"] = "No hay facturas registradas recientemente.",
            ["Inicio_NuevaColeccion"] = "NUEVA COLECCIÓN",
            ["Inicio_PromoTitulo"] = "Monturas & Lentes 2026",
            ["Inicio_PromoSubtitulo"] = "Descubre las últimas tendencias en salud visual y estilo.",
            ["Inicio_VerTienda"] = "Ver tienda",

            // Facturas
            ["Facturas_Titulo"] = "Mis Facturas",
            ["Facturas_Subtitulo"] = "Comprobantes y recibos de pago",
            ["Facturas_SinFacturas"] = "Sin facturas registradas",
            ["Facturas_SinFacturasDesc"] = "Cuando realices compras o pagos, tus facturas aparecerán aquí.",
            ["Facturas_Detalle_Emision"] = "Fecha de Emisión:",
            ["Facturas_Detalle_Estado"] = "Estado de Pago:",
            ["Facturas_Detalle_Metodo"] = "Método de Pago:",
            ["Facturas_Detalle_Compra"] = "Detalle de la Compra:",
            ["Facturas_Detalle_Subtotal"] = "Subtotal (Sin IVA):",
            ["Facturas_Detalle_IVA"] = "Impuestos (IVA 19%):",
            ["Facturas_Detalle_Total"] = "Total Facturado:",
            ["Facturas_Detalle_Cerrar"] = "Cerrar Factura",
            ["Facturas_Detalle_TituloModal"] = "FACTURA ELECTRÓNICA DE VENTA (DIAN)",
            ["Facturas_Detalle_Pedido"] = "Pedido:",
            ["Facturas_Detalle_FechaPago"] = "Fecha de Pago:",
            ["Facturas_Detalle_ClienteTitulo"] = "Datos del Adquiriente (Cliente)",
            ["Facturas_Detalle_ClienteNombre"] = "Nombre:",
            ["Facturas_Detalle_ClienteDocumento"] = "Documento:",
            ["Facturas_Detalle_ClienteCorreo"] = "Correo:",
            ["Facturas_Detalle_ClienteTelefono"] = "Teléfono:",
            ["Facturas_Detalle_DireccionEnvio"] = "Dirección de Entrega:",
            ["Facturas_Detalle_ColProducto"] = "Producto",
            ["Facturas_Detalle_ColCant"] = "Cant.",
            ["Facturas_Detalle_ColPrecioUnit"] = "P. Unit.",
            ["Facturas_Detalle_ColIva"] = "IVA",
            ["Facturas_Detalle_ColTotal"] = "Total",
            ["Facturas_Detalle_DianTitulo"] = "Información Tributaria DIAN",
            ["Facturas_Detalle_Resolucion"] = "Resolución DIAN:",
            ["Facturas_Detalle_Rango"] = "Rango Autorizado:",
            ["Facturas_Detalle_Cufe"] = "CUFE:",
            ["Facturas_Detalle_Cargando"] = "Cargando detalle de factura...",
            ["Facturas_Detalle_ErrorCargar"] = "No se pudo cargar el detalle de la factura.",
            ["Facturas_Detalle_DescargarPdf"] = "Descargar PDF (DIAN)",
            ["Facturas_Detalle_DescargandoPdf"] = "Descargando PDF...",
            ["Facturas_Detalle_PdfError"] = "No fue posible descargar o abrir el PDF de la factura.",

            // Citas
            ["Citas_Titulo"] = "Citas y Consulta",
            ["Citas_Subtitulo"] = "Atención clínica con optómetra",
            ["Citas_ProximaCitaHeader"] = "PRÓXIMA CITA",
            ["Citas_Reprogramar"] = "Reprogramar",
            ["Citas_Cancelar"] = "Cancelar",
            ["Citas_SinProxima"] = "No tienes citas pendientes",
            ["Citas_SinProximaDesc"] = "Programa tu examen visual o control con nuestro equipo de optometría.",
            ["Citas_AgendarNueva"] = "+ Agendar nueva cita",
            ["Citas_HistorialHeader"] = "HISTORIAL DE CONSULTAS",
            ["Citas_SinHistorial"] = "No hay registros en el historial de citas.",
            ["Citas_Aviso"] = "Aviso",
            ["Citas_NoModificable"] = "Esta cita ya no puede ser modificada.",
            ["Citas_NoCancelable"] = "Esta cita ya no puede ser cancelada.",
            ["Citas_ConfirmarCancelacion"] = "¿Estás seguro de que deseas cancelar tu cita?",
            ["Citas_SiCancelar"] = "Sí, cancelar",
            ["Citas_No"] = "No",
            ["Citas_CanceladaExito"] = "Tu cita ha sido cancelada exitosamente.",
            ["Citas_ErrorCancelar"] = "No se pudo cancelar la cita.",
            ["Citas_VerDetalles"] = "Ver detalles",
            ["Citas_Ninguna"] = "Ninguna",

            // Agendar Cita
            ["Agendar_Titulo"] = "Agendar Cita Médica",
            ["Agendar_ReprogramarTitulo"] = "Reprogramar Cita",
            ["Agendar_Subtitulo"] = "Selecciona el servicio y fecha deseada",
            ["Agendar_ReprogramarSubtitulo"] = "Selecciona una nueva fecha y hora para tu consulta",
            ["Agendar_Servicio"] = "Servicio",
            ["Agendar_Fecha"] = "Fecha",
            ["Agendar_Hora"] = "Hora",
            ["Agendar_Notas"] = "Motivo u observaciones (opcional)",
            ["Agendar_NotasPlaceholder"] = "Describe cualquier síntoma o solicitud especial...",
            ["Agendar_Boton"] = "Confirmar y Agendar Cita",
            ["Agendar_BotonReprogramar"] = "Confirmar Nueva Fecha",
            ["Agendar_BotonCancelar"] = "Cancelar",
            ["Agendar_ExitoTitulo"] = "¡Cita Agendada!",
            ["Agendar_ReprogramadaTitulo"] = "¡Cita Reprogramada!",

            // Perfil
            ["Perfil_ThemeLabel"] = "Tema de la App / App Theme",
            ["Perfil_ThemeLight"] = "Claro",
            ["Perfil_ThemeDark"] = "Oscuro",
            ["Perfil_LogoutConfirm"] = "¿Estás seguro de que deseas salir de LentSoft?",
            ["Perfil_LogoutYes"] = "Sí, salir",
            ["Perfil_LogoutCancel"] = "Cancelar",
            ["Perfil_Subtitle"] = "Salud visual de alta precisión · Bogotá, Colombia",
            ["Perfil_EmptyFavoritesTitle"] = "Aún no tienes productos favoritos",
            ["Perfil_EmptyFavoritesDesc"] = "Toca el ícono de corazón en cualquier producto para guardarlo aquí.",
            ["Perfil_EmptyOrdersTitle"] = "Aún no has realizado pedidos",
            ["Perfil_EmptyOrdersDesc"] = "Tus compras realizadas en la tienda aparecerán en esta sección.",
            ["Perfil_TotalLabel"] = "Total:",
            ["Perfil_LoadingFormula"] = "Consultando tu fórmula médica...",
            ["Perfil_ConnectingSecurely"] = "Conectando de forma segura con el servidor",
            ["Perfil_FormulaOfflineNotice"] = "Modo sin conexión · Mostrando última fórmula sincronizada",
            ["Perfil_NoFormulaTitle"] = "No tienes una fórmula médica registrada",
            ["Perfil_NoFormulaDesc"] = "Agenda tu cita de optometría con nuestros especialistas para obtener tu prescripción personalizada.",
            ["Perfil_ScheduleAppointment"] = "Agendar Cita Médica",
            ["Perfil_FormulaErrorTitle"] = "No fue posible cargar tu fórmula",
            ["Perfil_MyDataTitle"] = "Mis Datos Personales",
            ["Perfil_Field_Nombre"] = "Nombre",
            ["Perfil_Field_Email"] = "Email",
            ["Perfil_Field_Telefono"] = "Teléfono",
            ["Perfil_Field_Documento"] = "Documento",
            ["Perfil_Field_NotRegistered"] = "No registrado",
            ["Perfil_AddressesTitle"] = "Mis Direcciones",
            ["Perfil_AddressesDesc"] = "Dirección de entrega predeterminada:",
            ["Perfil_DefaultAddress"] = "Calle 45 # 12 - 34, Bogotá D.C.",
            ["Perfil_SecurityTitle"] = "Seguridad y Contraseña",
            ["Perfil_SecurityDesc"] = "Tu cuenta cuenta con autenticación segura por Token JWT.\nPuedes cambiar tu clave en el portal web o solicitando restablecimiento.",
            ["Perfil_NotificationsTitle"] = "Notificaciones",
            ["Perfil_NotificationsDesc"] = "Notificaciones de citas activadas.\nRecordatorios automáticos vía correo electrónico activos.",
            ["Perfil_FormulaSessionExpired"] = "Sesión expirada. Por favor vuelve a iniciar sesión.",
            ["Perfil_FormulaLoadError"] = "No fue posible conectar con el servidor para consultar tu prescripción médica.",

            // Prescripción / Fórmula médica
            ["Formula_Eye"] = "Ojo",
            ["Formula_Sphere"] = "ESF",
            ["Formula_Cylinder"] = "CIL",
            ["Formula_Axis"] = "EJE",
            ["Formula_PD"] = "DP",
            ["Formula_OD"] = "OD (Der.)",
            ["Formula_OI"] = "OI (Izq.)",

            // Validaciones Agendar Cita
            ["Agendar_Val_Validacion"] = "Validación",
            ["Agendar_Val_ServicioRequerido"] = "Por favor selecciona un servicio.",
            ["Agendar_Val_FechaNoValida"] = "Fecha no válida",
            ["Agendar_Val_FechaPasada"] = "No puedes agendar citas en fechas pasadas. Selecciona una fecha a partir de hoy.",
            ["Agendar_Val_DiaNoHabil"] = "Día no hábil",
            ["Agendar_Val_Domingo"] = "La clínica atiende de lunes a sábado. No es posible agendar citas los domingos.",
            ["Agendar_Val_ClinicaCerrada"] = "Clínica cerrada hoy",
            ["Agendar_Val_CerradoHoy"] = "La clínica ya cerró su jornada de citas por el día de hoy (horario hasta las 6:00 p.m., última cita 5:00 p.m.). Por favor selecciona una fecha a partir de mañana.",
            ["Agendar_Val_HorarioNoPermitido"] = "Horario no permitido",
            ["Agendar_Val_FueraDeHorario"] = "El horario de atención es únicamente de lunes a sábado, entre 8:00 a.m. y 6:00 p.m. La última cita disponible inicia a las 5:00 p.m.",
            ["Agendar_Val_HoraNoValida"] = "Hora no válida",
            ["Agendar_Val_HoraPasada"] = "La hora seleccionada ({0}) ya pasó el día de hoy. Debe ser posterior a las {1}.",
            ["Agendar_Val_Notas"] = "Validación de notas",
            ["Agendar_Val_NotasMax"] = "El motivo de consulta u observaciones no puede superar los 500 caracteres.",
            ["Agendar_NotaHorario"] = "ℹ️ Horario: Lunes a Sábado de 8:00 a.m. a 6:00 p.m. Asignaremos automáticamente un optómetra disponible.",

            // Tienda Modales / Checkout
            ["Tienda_MetodoPago"] = "Método de Pago",
            ["Tienda_EntornoSeguro"] = "Entorno Seguro de Simulación:",
            ["Tienda_SimulacionDesc"] = "Las transacciones bancarias son simuladas internamente. Ningún dato real de tarjeta de crédito será enviado a procesadores externos ni validado contra instituciones bancarias.",
            ["Tienda_ChatPlaceholder"] = "Escribe tu consulta médica o sobre productos...",
            ["Tienda_ResumenCompra"] = "Resumen de Compra",
            ["Tienda_TotalPagar"] = "Total a Pagar:",
            ["Tienda_AsistenteVisual"] = "Asistente de Salud Visual",
            ["Tienda_AddressPlaceholder"] = "Ingresa tu dirección completa de entrega",
            ["Tienda_CardHolderPlaceholder"] = "Ej. Juan Pérez",
            ["Tienda_CardExpiryPlaceholder"] = "MM/AA",
            ["Send"] = "Enviar",

            // Register Placeholders
            ["Register_NamePlaceholder"] = "Ej: Carlos",
            ["Register_LastNamePlaceholder"] = "Ej: Pérez",
            ["Register_DocNumberPlaceholder"] = "12345678",
            ["Register_PhonePlaceholder"] = "300 123 4567",
            ["Register_EmailPlaceholder"] = "correo@ejemplo.com",
            ["Register_PasswordPlaceholder"] = "Mínimo 8 caracteres",
            ["Register_ConfirmPasswordPlaceholder"] = "Repite tu contraseña",

            // Asistente Virtual / Chat
            ["Chat_ErrProcesar"] = "En este momento el servicio del asistente no pudo procesar tu respuesta. Por favor intenta más tarde.",
            ["Chat_ErrConexion"] = "No se pudo conectar con el asistente de salud visual. Verifica tu conexión a internet.",
            ["Chat_ErrGeneral"] = "Ocurrió un error al consultar el asistente virtual. Por favor intenta de nuevo.",

            // Errores de API
            ["Api_Error_LoadProducts"] = "No fue posible cargar los productos. Por favor intenta de nuevo.",
            ["Api_Error_LoadProductsData"] = "No se pudieron cargar los datos de productos.",
            ["Api_Error_InvalidProductsResponse"] = "Respuesta inválida del servidor al cargar los productos.",
            ["Api_Error_ConnectionProducts"] = "Ocurrió un error de conexión al cargar los productos. Por favor intenta de nuevo.",
            ["Api_Error_LoadInvoices"] = "No fue posible cargar las facturas. Por favor intenta de nuevo.",
            ["Api_Error_LoadInvoicesData"] = "No se pudieron cargar los datos de las facturas.",
            ["Api_Error_InvalidInvoicesResponse"] = "Respuesta inválida del servidor al cargar las facturas.",
            ["Api_Error_ConnectionInvoices"] = "Ocurrió un error de conexión al cargar las facturas. Por favor intenta de nuevo.",
            ["Api_Error_LoadAppointments"] = "No fue posible cargar las citas. Por favor intenta de nuevo.",
            ["Api_Error_LoadAppointmentsData"] = "No se pudieron cargar los datos de las citas.",
            ["Api_Error_InvalidAppointmentsResponse"] = "Respuesta inválida del servidor al cargar las citas.",
            ["Api_Error_ConnectionAppointments"] = "Ocurrió un error de conexión al cargar las citas. Por favor intenta de nuevo.",
            ["Api_Error_CreateAppointment"] = "Error al agendar la cita. Por favor intenta de nuevo.",
            ["Api_Error_CancelAppointment"] = "Error al cancelar la cita. Por favor intenta de nuevo.",
            ["Api_Error_RescheduleAppointment"] = "Error al reprogramar la cita. Por favor intenta de nuevo.",
            ["Api_Error_Unauthorized"] = "Sesión expirada o no autorizada. Por favor inicia sesión nuevamente.",
            ["Api_Error_LoadFormula"] = "No fue posible cargar la fórmula médica.",
            ["Api_Error_ConnectionFormula"] = "No fue posible conectar con el servidor para consultar tu prescripción médica.",
            ["Api_Error_RegisterUser"] = "No se pudo registrar el usuario.",
            ["Api_Error_LoadProfile"] = "Error al cargar el perfil de usuario.",
            ["Api_Error_Checkout"] = "No se pudo completar el pago. Verifica los datos e intenta de nuevo.",
            ["Api_Error_LoadOrders"] = "No fue posible cargar tus pedidos. Por favor intenta de nuevo.",
            ["Api_Error_LoadInvoiceDetail"] = "No fue posible cargar el detalle de la factura.",
            ["Api_Error_DownloadInvoicePdf"] = "No fue posible descargar el PDF de la factura.",
            ["Perfil_LoadingOrders"] = "Cargando tus pedidos...",
            ["Tienda_Val_CampoRequerido"] = "Campo Requerido",
            ["Tienda_Val_DireccionRequerida"] = "Por favor ingresa la dirección completa de envío.",
            ["Tienda_Val_TitularRequerido"] = "Por favor ingresa el nombre que figura en la tarjeta.",
            ["Tienda_Val_TarjetaInvalidaTitulo"] = "Tarjeta Inválida",
            ["Tienda_Val_TarjetaInvalida"] = "El número de tarjeta ingresado no es válido (verificación Luhn fallida).",
            ["Tienda_Val_FechaInvalidaTitulo"] = "Fecha Inválida",
            ["Tienda_Val_FechaInvalida"] = "La fecha de expiración debe tener el formato MM/AA (ejemplo: 08/28).",
            ["Tienda_Val_TarjetaExpiradaTitulo"] = "Tarjeta Expirada",
            ["Tienda_Val_TarjetaExpirada"] = "La fecha de vencimiento de la tarjeta ya caducó.",
            ["Tienda_Val_CvvInvalidoTitulo"] = "CVV Inválido",
            ["Tienda_Val_CvvInvalido"] = "El código de seguridad CVV debe tener 3 o 4 dígitos.",
            ["Tienda_Val_CarritoVacioTitulo"] = "Carrito Vacío",
            ["Tienda_Val_CarritoVacio"] = "No tienes productos en tu carrito para realizar el pago.",
            ["Tienda_CheckoutProcessing"] = "Procesando pago...",
            ["Tienda_CheckoutSuccessWithInvoice"] = "¡Compra exitosa! Factura: {0}",
            ["Tienda_CheckoutErrorTitle"] = "No se pudo procesar el pago",

            // Tienda & Common
            ["ShopTitle"] = "Tienda Óptica",
            ["SearchPlaceholder"] = "Buscar monturas, lentes...",
            ["All"] = "Todas",
            ["Frames"] = "Monturas",
            ["ContactLenses"] = "Contacto",
            ["Sun"] = "Sol",
            ["Accessories"] = "Accesorios",
            ["AddToCart"] = "Añadir al Carrito",
            ["CloseDetail"] = "Cerrar Detalle",
            ["Description"] = "Descripción",
            ["WarrantyTitle"] = "Garantía incluida",
            ["WarrantyDesc"] = "Cobertura de 12 meses ante defectos de fábrica en todas tus monturas.",
            ["ShippingTitle"] = "Envío gratis",
            ["ShippingDesc"] = "Recibe tu pedido a domicilio en un plazo de 3 a 5 días hábiles sin costo.",
            ["QualityTitle"] = "Calidad garantizada",
            ["QualityDesc"] = "Materiales duraderos, cómodos y avalados por profesionales de la salud visual.",
            ["InStock"] = "en stock",
            ["CartTitle"] = "Tu Carrito de Compras",
            ["CheckoutButton"] = "Proceder al pago =",
            ["PaymentTitle"] = "Método de Pago Simulado",
            ["CardNumber"] = "Número de Tarjeta",
            ["CardHolder"] = "Nombre en la Tarjeta",
            ["Expiry"] = "Fecha de Expiración",
            ["Cvv"] = "CVV",
            ["Address"] = "Dirección de Envío",
            ["ConfirmPayment"] = "Confirmar Pago",
            ["Back"] = "← Regresar",
            ["Total"] = "Total General",
            ["Products"] = "Productos",
            ["Shipping"] = "Envío",
            ["Free"] = "Gratis",
            ["AddedToCart"] = "Producto añadido al carrito",
            ["PaymentSuccess"] = "¡Pago realizado con éxito!",
            ["AppointmentsTitle"] = "Agendar Cita Médica",
            ["SelectService"] = "Selecciona un servicio",
            ["ConfirmAppointment"] = "Confirmar y Agendar Cita",
            ["MyProfile"] = "Mi Perfil",
            ["MyFavorites"] = "Mis Favoritos",
            ["MyOrders"] = "Mis Pedidos",
            ["OpticPrescription"] = "Fórmula óptica",
            ["MyData"] = "Mis datos",
            ["Addresses"] = "Direcciones",
            ["Language"] = "Idioma / Language",
            ["Security"] = "Seguridad",
            ["Notifications"] = "Notificaciones",
            ["Logout"] = "Cerrar sesión",
            ["NoProductsFound"] = "No se encontraron productos",
            ["TryAnotherCategory"] = "Prueba con otra categoría o búsqueda.",
            ["EmptyCartText"] = "Tu carrito está vacío",
            ["EmptyCartSubtext"] = "Explora la tienda y añade tus productos preferidos.",
            ["PrescriptionLoading"] = "Consultando tu fórmula médica...",
            ["NoPrescriptionTitle"] = "No tienes una fórmula médica registrada",
            ["NoPrescriptionSubtitle"] = "Agenda tu cita de optometría con nuestros especialistas para obtener tu prescripción personalizada.",
            ["ScheduleAppointment"] = "Agendar cita",
            ["PrescriptionOfflineNotice"] = "Modo sin conexión - Mostrando última fórmula sincronizada."
        },
        ["EN"] = new(StringComparer.OrdinalIgnoreCase)
        {
            // Tabs
            ["Tab_Inicio"] = "Home",
            ["Tab_Tienda"] = "Shop",
            ["Tab_Facturas"] = "Invoices",
            ["Tab_Citas"] = "Appointments",
            ["Tab_Perfil"] = "Profile",

            // General / Error / Network
            ["ErrorTitle"] = "Connection Error",
            ["Retry"] = "Retry",
            ["Close"] = "Close",
            ["Accept"] = "OK",
            ["Understood"] = "Understood",
            ["Aviso"] = "Notice",
            ["Error"] = "Error",
            ["Error_Timeout"] = "The server took too long to respond (more than 15 seconds). Please try again.",
            ["Error_NoConnection"] = "No connection to the server. Check your internet connection and try again.",
            ["Error_Generic"] = "An error occurred. Please try again.",

            // Login
            ["Login_Title"] = "Log In",
            ["Login_Subtitle"] = "Optics · Store & Clinic",
            ["Login_Welcome"] = "Welcome back",
            ["Login_Desc"] = "Log in to your account to manage your appointments, purchases and prescriptions.",
            ["Login_Email"] = "Email Address",
            ["Login_EmailPlaceholder"] = "example@email.com",
            ["Login_Password"] = "Password",
            ["Login_PasswordPlaceholder"] = "Your password",
            ["Login_ForgotPass"] = "Forgot your password?",
            ["Login_Button"] = "Log In",
            ["Login_NoAccount"] = "Don't have an account?",
            ["Login_CreateAccount"] = "Create account",
            ["Login_RequiredFields"] = "Please enter your email and password.",
            ["Login_Error"] = "Failed to log in.",
            ["Login_ForgotTitle"] = "Password Recovery",
            ["Login_ForgotPrompt"] = "Enter your email address to receive a reset link:",
            ["Login_ForgotSent"] = "If the email is registered, you will receive a recovery link shortly.",
            ["Login_Send"] = "Send",
            ["Login_Cancel"] = "Cancel",

            // Register
            ["Register_Title"] = "Create Account",
            ["Register_Subtitle"] = "Join LentSoft in just a few seconds",
            ["Register_Name"] = "First Name",
            ["Register_LastName"] = "Last Name",
            ["Register_DocType"] = "Doc Type",
            ["Register_DocNumber"] = "Document Number",
            ["Register_Phone"] = "Phone",
            ["Register_Email"] = "Email Address",
            ["Register_Password"] = "Password",
            ["Register_ConfirmPassword"] = "Confirm Password",
            ["Register_Button"] = "Create account",
            ["Register_AlreadyHaveAccount"] = "Already have an account? Log in",
            ["Register_AllFieldsRequired"] = "All fields are required.",
            ["Register_InvalidEmail"] = "Please enter a valid email address.",
            ["Register_InvalidPhone"] = "The phone number must contain between 7 and 15 digits.",
            ["Register_PasswordMinLength"] = "The password must be at least 6 characters long.",
            ["Register_PasswordMismatch"] = "Passwords do not match.",
            ["Register_Error"] = "Failed to register account.",

            // Inicio
            ["Inicio_GreetingDefault"] = "Hello, User",
            ["Inicio_ProximaCita"] = "Upcoming appointment",
            ["Inicio_SinCitas"] = "You have no scheduled appointments",
            ["Inicio_AgendarConsulta"] = "Book appointment",
            ["Inicio_UltimaFactura"] = "Latest invoice",
            ["Inicio_SinFacturas"] = "No invoices recently recorded.",
            ["Inicio_NuevaColeccion"] = "NEW COLLECTION",
            ["Inicio_PromoTitulo"] = "Frames & Lenses 2026",
            ["Inicio_PromoSubtitulo"] = "Discover the latest trends in eye health and eyewear style.",
            ["Inicio_VerTienda"] = "Visit store",

            // Facturas
            ["Facturas_Titulo"] = "My Invoices",
            ["Facturas_Subtitulo"] = "Payment receipts and vouchers",
            ["Facturas_SinFacturas"] = "No invoices recorded",
            ["Facturas_SinFacturasDesc"] = "When you make purchases or payments, your invoices will appear here.",
            ["Facturas_Detalle_Emision"] = "Issue Date:",
            ["Facturas_Detalle_Estado"] = "Payment Status:",
            ["Facturas_Detalle_Metodo"] = "Payment Method:",
            ["Facturas_Detalle_Compra"] = "Purchase Details:",
            ["Facturas_Detalle_Subtotal"] = "Subtotal (excl. VAT):",
            ["Facturas_Detalle_IVA"] = "Taxes (19% VAT):",
            ["Facturas_Detalle_Total"] = "Total Invoiced:",
            ["Facturas_Detalle_Cerrar"] = "Close Invoice",
            ["Facturas_Detalle_TituloModal"] = "ELECTRONIC SALES INVOICE (DIAN)",
            ["Facturas_Detalle_Pedido"] = "Order:",
            ["Facturas_Detalle_FechaPago"] = "Payment Date:",
            ["Facturas_Detalle_ClienteTitulo"] = "Customer Information",
            ["Facturas_Detalle_ClienteNombre"] = "Name:",
            ["Facturas_Detalle_ClienteDocumento"] = "Document:",
            ["Facturas_Detalle_ClienteCorreo"] = "Email:",
            ["Facturas_Detalle_ClienteTelefono"] = "Phone:",
            ["Facturas_Detalle_DireccionEnvio"] = "Delivery Address:",
            ["Facturas_Detalle_ColProducto"] = "Product",
            ["Facturas_Detalle_ColCant"] = "Qty.",
            ["Facturas_Detalle_ColPrecioUnit"] = "Unit Price",
            ["Facturas_Detalle_ColIva"] = "VAT",
            ["Facturas_Detalle_ColTotal"] = "Total",
            ["Facturas_Detalle_DianTitulo"] = "DIAN Tax Information",
            ["Facturas_Detalle_Resolucion"] = "DIAN Resolution:",
            ["Facturas_Detalle_Rango"] = "Authorized Range:",
            ["Facturas_Detalle_Cufe"] = "CUFE:",
            ["Facturas_Detalle_Cargando"] = "Loading invoice details...",
            ["Facturas_Detalle_ErrorCargar"] = "Unable to load invoice details.",
            ["Facturas_Detalle_DescargarPdf"] = "Download PDF (DIAN)",
            ["Facturas_Detalle_DescargandoPdf"] = "Downloading PDF...",
            ["Facturas_Detalle_PdfError"] = "Unable to download or open the invoice PDF.",

            // Citas
            ["Citas_Titulo"] = "Appointments & Care",
            ["Citas_Subtitulo"] = "Clinical consultation with optometrist",
            ["Citas_ProximaCitaHeader"] = "UPCOMING APPOINTMENT",
            ["Citas_Reprogramar"] = "Reschedule",
            ["Citas_Cancelar"] = "Cancel",
            ["Citas_SinProxima"] = "No pending appointments",
            ["Citas_SinProximaDesc"] = "Schedule your eye examination or check-up with our optometrist team.",
            ["Citas_AgendarNueva"] = "+ Book new appointment",
            ["Citas_HistorialHeader"] = "CONSULTATION HISTORY",
            ["Citas_SinHistorial"] = "No appointment history records found.",
            ["Citas_Aviso"] = "Notice",
            ["Citas_NoModificable"] = "This appointment can no longer be modified.",
            ["Citas_NoCancelable"] = "This appointment can no longer be canceled.",
            ["Citas_ConfirmarCancelacion"] = "Are you sure you want to cancel your appointment?",
            ["Citas_SiCancelar"] = "Yes, cancel",
            ["Citas_No"] = "No",
            ["Citas_CanceladaExito"] = "Your appointment has been successfully canceled.",
            ["Citas_ErrorCancelar"] = "Could not cancel appointment.",
            ["Citas_VerDetalles"] = "View details",
            ["Citas_Ninguna"] = "None",

            // Agendar Cita
            ["Agendar_Titulo"] = "Schedule Eye Appointment",
            ["Agendar_ReprogramarTitulo"] = "Reschedule Appointment",
            ["Agendar_Subtitulo"] = "Select your desired service and date",
            ["Agendar_ReprogramarSubtitulo"] = "Select a new date and time for your consultation",
            ["Agendar_Servicio"] = "Service",
            ["Agendar_Fecha"] = "Date",
            ["Agendar_Hora"] = "Time",
            ["Agendar_Notas"] = "Reason or remarks (optional)",
            ["Agendar_NotasPlaceholder"] = "Describe any symptoms or special requests...",
            ["Agendar_Boton"] = "Confirm & Book Appointment",
            ["Agendar_BotonReprogramar"] = "Confirm New Date",
            ["Agendar_BotonCancelar"] = "Cancel",
            ["Agendar_ExitoTitulo"] = "Appointment Booked!",
            ["Agendar_ReprogramadaTitulo"] = "Appointment Rescheduled!",

            // Perfil
            ["Perfil_ThemeLabel"] = "App Theme / Tema de la App",
            ["Perfil_ThemeLight"] = "Light",
            ["Perfil_ThemeDark"] = "Dark",
            ["Perfil_LogoutConfirm"] = "Are you sure you want to log out of LentSoft?",
            ["Perfil_LogoutYes"] = "Yes, log out",
            ["Perfil_LogoutCancel"] = "Cancel",
            ["Perfil_Subtitle"] = "High-precision vision care · Bogotá, Colombia",
            ["Perfil_EmptyFavoritesTitle"] = "You don't have any favorite products yet",
            ["Perfil_EmptyFavoritesDesc"] = "Tap the heart icon on any product to save it here.",
            ["Perfil_EmptyOrdersTitle"] = "You haven't placed any orders yet",
            ["Perfil_EmptyOrdersDesc"] = "Your purchases made in the store will appear in this section.",
            ["Perfil_TotalLabel"] = "Total:",
            ["Perfil_LoadingFormula"] = "Loading your medical prescription...",
            ["Perfil_ConnectingSecurely"] = "Connecting securely to the server",
            ["Perfil_FormulaOfflineNotice"] = "Offline mode · Showing last synchronized prescription",
            ["Perfil_NoFormulaTitle"] = "No medical prescription registered",
            ["Perfil_NoFormulaDesc"] = "Schedule an eye appointment with our specialists to get your personalized prescription.",
            ["Perfil_ScheduleAppointment"] = "Schedule Medical Appointment",
            ["Perfil_FormulaErrorTitle"] = "Unable to load your prescription",
            ["Perfil_MyDataTitle"] = "My Personal Data",
            ["Perfil_Field_Nombre"] = "Name",
            ["Perfil_Field_Email"] = "Email",
            ["Perfil_Field_Telefono"] = "Phone",
            ["Perfil_Field_Documento"] = "Document",
            ["Perfil_Field_NotRegistered"] = "Not registered",
            ["Perfil_AddressesTitle"] = "My Addresses",
            ["Perfil_AddressesDesc"] = "Default shipping address:",
            ["Perfil_DefaultAddress"] = "Calle 45 # 12 - 34, Bogotá D.C.",
            ["Perfil_SecurityTitle"] = "Security & Password",
            ["Perfil_SecurityDesc"] = "Your account is secured with JWT Token authentication.\nYou can change your password on the web portal or by requesting a reset.",
            ["Perfil_NotificationsTitle"] = "Notifications",
            ["Perfil_NotificationsDesc"] = "Appointment notifications enabled.\nAutomatic email reminders active.",
            ["Perfil_FormulaSessionExpired"] = "Session expired. Please log in again.",
            ["Perfil_FormulaLoadError"] = "Unable to connect to the server to check your medical prescription.",

            // Prescripción / Fórmula médica
            ["Formula_Eye"] = "Eye",
            ["Formula_Sphere"] = "SPH",
            ["Formula_Cylinder"] = "CYL",
            ["Formula_Axis"] = "AXIS",
            ["Formula_PD"] = "PD",
            ["Formula_OD"] = "OD (Right)",
            ["Formula_OI"] = "OS (Left)",

            // Validaciones Agendar Cita
            ["Agendar_Val_Validacion"] = "Validation",
            ["Agendar_Val_ServicioRequerido"] = "Please select a service.",
            ["Agendar_Val_FechaNoValida"] = "Invalid date",
            ["Agendar_Val_FechaPasada"] = "You cannot schedule appointments in the past. Select a date starting today.",
            ["Agendar_Val_DiaNoHabil"] = "Non-working day",
            ["Agendar_Val_Domingo"] = "The clinic is open from Monday to Saturday. Appointments cannot be scheduled on Sundays.",
            ["Agendar_Val_ClinicaCerrada"] = "Clinic closed today",
            ["Agendar_Val_CerradoHoy"] = "The clinic has closed appointments for today (hours until 6:00 p.m., last appointment 5:00 p.m.). Please select a date starting tomorrow.",
            ["Agendar_Val_HorarioNoPermitido"] = "Hours not allowed",
            ["Agendar_Val_FueraDeHorario"] = "Operating hours are Monday through Saturday, between 8:00 a.m. and 6:00 p.m. The last available appointment starts at 5:00 p.m.",
            ["Agendar_Val_HoraNoValida"] = "Invalid time",
            ["Agendar_Val_HoraPasada"] = "The selected time ({0}) has already passed today. It must be after {1}.",
            ["Agendar_Val_Notas"] = "Notes validation",
            ["Agendar_Val_NotasMax"] = "The consultation reason or notes cannot exceed 500 characters.",
            ["Agendar_NotaHorario"] = "ℹ️ Hours: Monday to Saturday from 8:00 a.m. to 6:00 p.m. We will automatically assign an available optometrist.",

            // Tienda Modales / Checkout
            ["Tienda_MetodoPago"] = "Payment Method",
            ["Tienda_EntornoSeguro"] = "Secure Simulation Environment:",
            ["Tienda_SimulacionDesc"] = "Bank transactions are simulated internally. No real credit card data will be sent to external processors or validated against banking institutions.",
            ["Tienda_ChatPlaceholder"] = "Write your medical consultation or product inquiry...",
            ["Tienda_ResumenCompra"] = "Purchase Summary",
            ["Tienda_TotalPagar"] = "Total to Pay:",
            ["Tienda_AsistenteVisual"] = "Vision Health Assistant",
            ["Tienda_AddressPlaceholder"] = "Enter your full delivery address",
            ["Tienda_CardHolderPlaceholder"] = "Ex. John Doe",
            ["Tienda_CardExpiryPlaceholder"] = "MM/YY",
            ["Send"] = "Send",

            // Register Placeholders
            ["Register_NamePlaceholder"] = "Ex: John",
            ["Register_LastNamePlaceholder"] = "Ex: Doe",
            ["Register_DocNumberPlaceholder"] = "12345678",
            ["Register_PhonePlaceholder"] = "300 123 4567",
            ["Register_EmailPlaceholder"] = "email@example.com",
            ["Register_PasswordPlaceholder"] = "Minimum 8 characters",
            ["Register_ConfirmPasswordPlaceholder"] = "Repeat your password",

            // Asistente Virtual / Chat
            ["Chat_ErrProcesar"] = "The assistant service could not process your response at this time. Please try again later.",
            ["Chat_ErrConexion"] = "Unable to connect to the vision health assistant. Please check your internet connection.",
            ["Chat_ErrGeneral"] = "An error occurred while consulting the virtual assistant. Please try again.",

            // Errores de API
            ["Api_Error_LoadProducts"] = "Unable to load products. Please try again.",
            ["Api_Error_LoadProductsData"] = "Could not load products data.",
            ["Api_Error_InvalidProductsResponse"] = "Invalid server response while loading products.",
            ["Api_Error_ConnectionProducts"] = "Connection error while loading products. Please try again.",
            ["Api_Error_LoadInvoices"] = "Unable to load invoices. Please try again.",
            ["Api_Error_LoadInvoicesData"] = "Could not load invoices data.",
            ["Api_Error_InvalidInvoicesResponse"] = "Invalid server response while loading invoices.",
            ["Api_Error_ConnectionInvoices"] = "Connection error while loading invoices. Please try again.",
            ["Api_Error_LoadAppointments"] = "Unable to load appointments. Please try again.",
            ["Api_Error_LoadAppointmentsData"] = "Could not load appointments data.",
            ["Api_Error_InvalidAppointmentsResponse"] = "Invalid server response while loading appointments.",
            ["Api_Error_ConnectionAppointments"] = "Connection error while loading appointments. Please try again.",
            ["Api_Error_CreateAppointment"] = "Error while scheduling the appointment. Please try again.",
            ["Api_Error_CancelAppointment"] = "Error while canceling the appointment. Please try again.",
            ["Api_Error_RescheduleAppointment"] = "Error while rescheduling the appointment. Please try again.",
            ["Api_Error_Unauthorized"] = "Session expired or unauthorized. Please log in again.",
            ["Api_Error_LoadFormula"] = "Unable to load medical prescription.",
            ["Api_Error_ConnectionFormula"] = "Could not connect to the server to check your medical prescription.",
            ["Api_Error_RegisterUser"] = "Could not register user.",
            ["Api_Error_LoadProfile"] = "Error loading user profile.",
            ["Api_Error_Checkout"] = "Could not complete payment. Check your details and try again.",
            ["Api_Error_LoadOrders"] = "Unable to load your orders. Please try again.",
            ["Api_Error_LoadInvoiceDetail"] = "Unable to load invoice details.",
            ["Api_Error_DownloadInvoicePdf"] = "Unable to download the invoice PDF.",
            ["Perfil_LoadingOrders"] = "Loading your orders...",
            ["Tienda_Val_CampoRequerido"] = "Required Field",
            ["Tienda_Val_DireccionRequerida"] = "Please enter the complete shipping address.",
            ["Tienda_Val_TitularRequerido"] = "Please enter the cardholder name.",
            ["Tienda_Val_TarjetaInvalidaTitulo"] = "Invalid Card",
            ["Tienda_Val_TarjetaInvalida"] = "The card number entered is invalid (Luhn check failed).",
            ["Tienda_Val_FechaInvalidaTitulo"] = "Invalid Date",
            ["Tienda_Val_FechaInvalida"] = "The expiration date must be in MM/YY format (example: 08/28).",
            ["Tienda_Val_TarjetaExpiradaTitulo"] = "Expired Card",
            ["Tienda_Val_TarjetaExpirada"] = "The card expiration date has already passed.",
            ["Tienda_Val_CvvInvalidoTitulo"] = "Invalid CVV",
            ["Tienda_Val_CvvInvalido"] = "The CVV security code must be 3 or 4 digits.",
            ["Tienda_Val_CarritoVacioTitulo"] = "Empty Cart",
            ["Tienda_Val_CarritoVacio"] = "You have no products in your cart to proceed with payment.",
            ["Tienda_CheckoutProcessing"] = "Processing payment...",
            ["Tienda_CheckoutSuccessWithInvoice"] = "Purchase successful! Invoice: {0}",
            ["Tienda_CheckoutErrorTitle"] = "Payment could not be processed",

            // Tienda & Common
            ["ShopTitle"] = "Optical Store",
            ["SearchPlaceholder"] = "Search frames, lenses...",
            ["All"] = "All",
            ["Frames"] = "Frames",
            ["ContactLenses"] = "Contact",
            ["Sun"] = "Sun",
            ["Accessories"] = "Accessories",
            ["AddToCart"] = "Add to Cart",
            ["CloseDetail"] = "Close Detail",
            ["Description"] = "Description",
            ["WarrantyTitle"] = "Warranty Included",
            ["WarrantyDesc"] = "12-month coverage for manufacturing defects on all your frames.",
            ["ShippingTitle"] = "Free Shipping",
            ["ShippingDesc"] = "Receive your order at home within 3 to 5 business days at no cost.",
            ["QualityTitle"] = "Guaranteed Quality",
            ["QualityDesc"] = "Durable, comfortable materials approved by eye care professionals.",
            ["InStock"] = "in stock",
            ["CartTitle"] = "Your Shopping Cart",
            ["CheckoutButton"] = "Proceed to Checkout =",
            ["PaymentTitle"] = "Simulated Payment Method",
            ["CardNumber"] = "Card Number",
            ["CardHolder"] = "Name on Card",
            ["Expiry"] = "Expiration Date",
            ["Cvv"] = "CVV",
            ["Address"] = "Shipping Address",
            ["ConfirmPayment"] = "Confirm Payment",
            ["Back"] = "← Back",
            ["Total"] = "Grand Total",
            ["Products"] = "Products",
            ["Shipping"] = "Shipping",
            ["Free"] = "Free",
            ["AddedToCart"] = "Product added to cart",
            ["PaymentSuccess"] = "Payment successful!",
            ["AppointmentsTitle"] = "Schedule Eye Appointment",
            ["SelectService"] = "Select a service",
            ["ConfirmAppointment"] = "Confirm & Schedule Appointment",
            ["MyProfile"] = "My Profile",
            ["MyFavorites"] = "My Favorites",
            ["MyOrders"] = "My Orders",
            ["OpticPrescription"] = "Optical Prescription",
            ["MyData"] = "My Personal Data",
            ["Addresses"] = "Addresses",
            ["Language"] = "Language / Idioma",
            ["Security"] = "Security",
            ["Notifications"] = "Notifications",
            ["Logout"] = "Log out",
            ["NoProductsFound"] = "No products found",
            ["TryAnotherCategory"] = "Try another category or search query.",
            ["EmptyCartText"] = "Your cart is empty",
            ["EmptyCartSubtext"] = "Browse the store and add your favorite items.",
            ["PrescriptionLoading"] = "Loading your medical prescription...",
            ["NoPrescriptionTitle"] = "No medical prescription found",
            ["NoPrescriptionSubtitle"] = "Schedule an appointment with our eye specialists to obtain your prescription.",
            ["ScheduleAppointment"] = "Schedule appointment",
            ["PrescriptionOfflineNotice"] = "Offline mode - Showing last synchronized prescription."
        }
    };

    public string GetString(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;

        if (_dictionary.TryGetValue(_currentLanguage, out var langDict) &&
            langDict.TryGetValue(key, out var value))
        {
            return value;
        }

        if (_dictionary.TryGetValue("ES", out var fallbackDict) &&
            fallbackDict.TryGetValue(key, out var fallbackValue))
        {
            return fallbackValue;
        }

        return key;
    }

    public void SetLanguage(string lang)
    {
        if (string.IsNullOrWhiteSpace(lang)) return;

        string normalized = lang.Trim().ToUpperInvariant();
        if (normalized != "ES" && normalized != "EN") normalized = "ES";

        if (_currentLanguage != normalized)
        {
            _currentLanguage = normalized;
            try
            {
                Preferences.Default.Set("lentsoft_lang", _currentLanguage);
            }
            catch { }

            LanguageChanged?.Invoke(this, EventArgs.Empty);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
        }
    }

    public string TranslateProductTitle(string originalTitle)
    {
        if (string.IsNullOrWhiteSpace(originalTitle) || _currentLanguage == "ES")
            return originalTitle;

        if (originalTitle.Contains("Estuche", StringComparison.OrdinalIgnoreCase))
            return "Premium Eyewear Case";
        if (originalTitle.Contains("Líquido", StringComparison.OrdinalIgnoreCase) || originalTitle.Contains("Limpiador", StringComparison.OrdinalIgnoreCase))
            return "Lens Cleaning Solution 120ml";
        if (originalTitle.Contains("Acuvue", StringComparison.OrdinalIgnoreCase))
            return "Acuvue Contact Lenses (Pack x6)";
        if (originalTitle.Contains("Graduados", StringComparison.OrdinalIgnoreCase))
            return "Classic Prescription Glasses";
        if (originalTitle.Contains("Oakley", StringComparison.OrdinalIgnoreCase))
            return "Oakley Sport Eyewear Frame";
        if (originalTitle.Contains("Aviator", StringComparison.OrdinalIgnoreCase))
            return "Ray-Ban Aviator Sunglasses";

        return originalTitle;
    }
}
