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
