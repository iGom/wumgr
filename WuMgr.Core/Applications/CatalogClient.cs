using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using Microsoft.Win32;

namespace WuMgr.Core.Applications;

internal sealed record CatalogRegion(string Market,string Locale)
{
    internal static CatalogRegion Resolve(string? market,string? locale)
    {
        var culture=CultureInfo.GetCultureInfo(locale ?? (CultureInfo.CurrentUICulture.Name.Length>0 ? CultureInfo.CurrentUICulture.Name : "en-US"));
        if (culture.IsNeutralCulture || culture.Name.Length==0) throw new ArgumentException("Use a specific catalog locale.");
        var country=market ?? new RegionInfo(culture.Name).TwoLetterISORegionName;
        if (country.Length!=2 || !country.All(char.IsAsciiLetter)) throw new ArgumentException("Use a two-letter catalog market.");
        return new(new RegionInfo(country.ToUpperInvariant()).TwoLetterISORegionName,culture.Name);
    }
}
internal sealed class CatalogClient(HttpClient http,CatalogRegion region,string device)
{
    private const string Endpoint="https://fe3.delivery.mp.microsoft.com/ClientWebService/client.asmx";
    private const int MaxBytes=16*1024*1024;
    internal static readonly HttpClient Http=new(new HttpClientHandler { AllowAutoRedirect=false,UseCookies=false,
        AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate }) { Timeout=TimeSpan.FromSeconds(20) };
    [DllImport("kernel32.dll")] private static extern bool GetProductInfo(int major,int minor,int spMajor,int spMinor,out uint sku);
    internal static string Device(string locale)
    {
        var os=Environment.OSVersion.Version;
        var ubr=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","UBR",null);
        var version=ubr is int u ? new Version(os.Major,os.Minor,os.Build,u) : os;
        return $"OSVersion={version};AppVer={version};OSArchitecture=AMD64;DeviceFamily=Windows.Desktop;App=WU;InstallLanguage={locale};OSUILocale={locale};"+
            (GetProductInfo(os.Major,os.Minor,0,0,out uint sku) ? $"OSSkuId={sku};" : "");
    }

    private async Task<string> Send(Func<HttpRequestMessage> create,CancellationToken token)
    {
        for(int attempt=0;;attempt++)
        {
            try {
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
                deadline.CancelAfter(TimeSpan.FromSeconds(20));
                using var request=create();
                using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,deadline.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException("Catalog endpoint returned "+(int)response.StatusCode,null,response.StatusCode);
                if (response.Content.Headers.ContentLength>MaxBytes) throw new InvalidDataException("Catalog response exceeds limit.");
                using var stream=await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
                using var buffer=new MemoryStream();
                var chunk=new byte[16384];
                int read;
                while ((read=await stream.ReadAsync(chunk,deadline.Token).ConfigureAwait(false))>0) {
                    if (buffer.Length+read>MaxBytes) throw new InvalidDataException("Catalog response exceeds limit.");
                    buffer.Write(chunk,0,read);
                }
                return Encoding.UTF8.GetString(buffer.ToArray()).TrimStart('\uFEFF');
            } catch(HttpRequestException e) when (attempt==0 && (e.StatusCode==null || e.StatusCode==HttpStatusCode.TooManyRequests || (int)e.StatusCode>=500)) {}
            catch(OperationCanceledException) when (!token.IsCancellationRequested) {
                if (attempt>0) throw new TimeoutException("Catalog request timed out.");
            }
            await Task.Delay(300,token).ConfigureAwait(false);
        }
    }

    internal async Task<DisplayProduct> Product(string product,CancellationToken token)
    {
        if (product.Length!=12 || !product.All(char.IsAsciiLetterOrDigit)) throw new InvalidDataException("Invalid product ID.");
        string uri=$"https://displaycatalog.mp.microsoft.com/v7.0/products/{product}?market={region.Market}&languages={Uri.EscapeDataString(region.Locale+","+region.Locale.Split('-')[0]+",neutral")}&fieldsTemplate=Details";
        return CatalogMetadata.Display(await Send(()=>new(HttpMethod.Get,uri),token).ConfigureAwait(false),product);
    }

    private static readonly XNamespace Service="http://www.microsoft.com/SoftwareDistribution/Server/ClientWebService";
    private static XElement E(string n,params object[] content)=>new(Service+n,content);
    private async Task<string> Soap(string action,IEnumerable<XElement> body,CancellationToken token)
    {
        XNamespace s="http://www.w3.org/2003/05/soap-envelope",a="http://www.w3.org/2005/08/addressing",
            ws="http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-secext-1.0.xsd",
            time="http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-utility-1.0.xsd",
            auth="http://schemas.microsoft.com/msus/2014/10/WindowsUpdateAuthorization";
        var now=DateTime.UtcNow;
        var xml=new XElement(s+"Envelope",new XElement(s+"Header",
            new XElement(a+"Action",new XAttribute(s+"mustUnderstand","1"),Service.NamespaceName+"/"+action),
            new XElement(a+"MessageID","urn:uuid:"+Guid.NewGuid()),new XElement(a+"To",new XAttribute(s+"mustUnderstand","1"),Endpoint),
            new XElement(ws+"Security",new XAttribute(s+"mustUnderstand","1"),new XElement(time+"Timestamp",new XElement(time+"Created",now),new XElement(time+"Expires",now.AddMinutes(10))),
                new XElement(auth+"WindowsUpdateTicketsToken",new XAttribute(time+"id","ClientMSA"),new XElement("TicketType",
                    new XAttribute("Name","MSA"),new XAttribute("Version","1.0"),new XAttribute("Policy","MBI_SSL"),action=="GetCookie" ? (object)new XElement("User") : "Retail")))),
            new XElement(s+"Body",E(action,body))).ToString(SaveOptions.DisableFormatting);
        return await Send(()=>new(HttpMethod.Post,Endpoint) { Content=new StringContent(xml,Encoding.UTF8,"application/soap+xml") },token).ConfigureAwait(false);
    }
    internal async Task<Fe3Batch> Category(Guid category,CancellationToken token,string? ring=null)
    {
        var now=DateTime.UtcNow;
        if (category==Guid.Empty) throw new ArgumentException("A nonempty WUA category ID is required.",nameof(category));
        var session=CatalogMetadata.Xml(await Soap("GetCookie",[E("oldCookie"),E("lastChange",now.AddYears(-2)),E("currentTime",now),E("protocolVersion","1.40")],token).ConfigureAwait(false));
        var cookie=CatalogMetadata.Named(session,"GetCookieResult").SingleOrDefault() ?? throw new InvalidDataException("FE3 cookie missing.");
        var encrypted=CatalogMetadata.Named(cookie,"EncryptedData").SingleOrDefault()?.Value;
        var expiration=CatalogMetadata.Named(cookie,"Expiration").SingleOrDefault()?.Value;
        if (string.IsNullOrEmpty(encrypted)||string.IsNullOrEmpty(expiration)) throw new InvalidDataException("Incomplete FE3 cookie.");
        var languages=new[]{region.Locale,region.Locale.Split('-')[0]}.Distinct().Select(l=>E("string",l)).ToArray();
        string profile=ring==null ? device : device+"FlightRing="+ring+";";
        var sync=await Soap("SyncUpdates",[E("cookie",E("Expiration",expiration),E("EncryptedData",encrypted)),
            E("parameters",E("ExpressQuery",false),E("InstalledNonLeafUpdateIDs",Fe3Expansion.InstalledNonLeafUpdateIds.ToArray().Select(id=>E("int",id))),E("OtherCachedUpdateIDs",Fe3Expansion.OtherCachedUpdateIds.ToArray().Select(id=>E("int",id))),E("SkipSoftwareSync",false),
            E("NeedTwoGroupOutOfScopeUpdates",true),E("FilterAppCategoryIds",E("CategoryIdentifier",E("Id",category))),
            E("TreatAppCategoryIdsAsInstalled",true),E("AlsoPerformRegularSync",false),E("ComputerSpec"),
            E("ExtendedUpdateInfoParameters",E("XmlUpdateFragmentTypes",E("XmlUpdateFragmentType","Extended")),E("Locales",languages)),
            E("ClientPreferredLanguages",languages),E("ProductsParameters",E("SyncCurrentVersionOnly",false),E("DeviceAttributes",profile),
            E("CallerAttributes","Interactive=1;IsSeeker=0;"),E("Products")))],token).ConfigureAwait(false);
        return CatalogMetadata.ParseBatch(sync);
    }
}
