namespace LentSoft.Mobile.Services;

public static class ApiConfig
{
    public const string ProductionBaseUrl = "https://lentsoft.dpdns.org/";

    public static string BaseUrl
    {
        get
        {
#if !DEBUG
            return ProductionBaseUrl;
#else
            if (DeviceInfo.Platform == DevicePlatform.Android)
            {
                return (DeviceInfo.DeviceType == DeviceType.Virtual)
                    ? "http://10.0.2.2:5000/"
                    : ProductionBaseUrl;
            }

            return "http://localhost:5000/";
#endif
        }
    }
}
