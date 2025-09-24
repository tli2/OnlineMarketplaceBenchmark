using Common.Entities;
using Common.Requests;
using Newtonsoft.Json;
using Common.Workload.CustomerWorker;
using Microsoft.Extensions.Logging;

namespace Common.Networking;

public interface ICartServiceClient
{
    public void Add(int customerId, CartItem item);

    public void Seal(int customerId);

    public bool Checkout(int customerId, CustomerCheckout checkoutInfo);
    
    public List<CartItem> GetCartItems(int customerId, string tid);
}

public interface IDeliveryServiceClient
{
    public bool Update(string tid);
}

public interface ISellerServiceClient
{
    public bool UpdatePrice(PriceUpdate priceUpdate);
    
    public bool UpdateProduct(Product product);

    public bool GetDashboard(int sellerId);
}

public class HttpCartServiceClient : ICartServiceClient
{
    private readonly HttpClient httpClient;
    private readonly string cartUrl, baseCheckoutUrl, baseAddCartUrl, baseSealCartUrl;
    
    public HttpCartServiceClient(HttpClient httpClient, string cartUrl)
    {
        this.httpClient = httpClient;
        
        this.cartUrl = cartUrl;
        baseCheckoutUrl = cartUrl + "/{0}/checkout";
        baseAddCartUrl = cartUrl + "/{0}/add";
        baseSealCartUrl = cartUrl + "/{0}/seal";   
    }
    
    public void Add(int customerId, CartItem item)
    {
        var payload = HttpUtils.BuildPayload(JsonConvert.SerializeObject(item));
        HttpRequestMessage message = new(HttpMethod.Patch, string.Format(this.baseAddCartUrl, customerId))
        {
            Content = payload
        };
        httpClient.Send(message, HttpCompletionOption.ResponseHeadersRead);
    }
    
    public void Seal(int customerId)
    {
        var message = new HttpRequestMessage(HttpMethod.Patch, string.Format(baseSealCartUrl, customerId));
        httpClient.Send(message);
    }

    public bool Checkout(int customerId, CustomerCheckout checkoutInfo)
    {
        var payload = HttpUtils.BuildPayload(JsonConvert.SerializeObject(checkoutInfo));
        HttpResponseMessage resp;
        resp = this.httpClient.Send(new(HttpMethod.Post,  string.Format(baseCheckoutUrl, customerId))
        {
            Content = payload
        });
        return resp.IsSuccessStatusCode;
    }

    public List<CartItem> GetCartItems(int customerId, string tid)
    {
        var url = cartUrl + "/" + customerId + "/history/" + tid;
        var resp = httpClient.Send(new(HttpMethod.Get, url));
        if (!resp.IsSuccessStatusCode) return null;
        using var reader = new StreamReader(resp.Content.ReadAsStream());
        return JsonConvert.DeserializeObject<List<CartItem>>(reader.ReadToEnd());
    }

}

public class HttpDeliveryServiceClient : IDeliveryServiceClient
{
    private readonly HttpClient httpClient;
    private readonly string shipmentUrl;
    
    public HttpDeliveryServiceClient(HttpClient httpClient, string shipmentUrl)
    {
        this.httpClient = httpClient;
        this.shipmentUrl = shipmentUrl;
    }
    
    public bool Update(string tid)
    {
        var message = new HttpRequestMessage(HttpMethod.Patch, shipmentUrl + "/" + tid);
        var resp = httpClient.Send(message);
        return resp.IsSuccessStatusCode;
    }
}

public class HttpSellerServiceClient : ISellerServiceClient
{
    private readonly HttpClient httpClient;
    private readonly string productUrl, sellerUrl;
    
    public HttpSellerServiceClient(HttpClient httpClient, string productUrl, string sellerUrl)
    {
        this.httpClient = httpClient;
        this.productUrl = productUrl;
        this.sellerUrl = sellerUrl;   
    }

    public bool UpdatePrice(PriceUpdate priceUpdate)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, productUrl);
        request.Content = HttpUtils.BuildPayload(JsonConvert.SerializeObject(priceUpdate));
        var resp = httpClient.Send(request, HttpCompletionOption.ResponseHeadersRead);
        return resp.IsSuccessStatusCode;
    }

    public bool UpdateProduct(Product product)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, productUrl);
        request.Content = HttpUtils.BuildPayload(JsonConvert.SerializeObject(product));
        var resp = httpClient.Send(request, HttpCompletionOption.ResponseHeadersRead);
        return resp.IsSuccessStatusCode;   
    }

    public bool GetDashboard(int sellerId)
    {
        HttpRequestMessage message = new(HttpMethod.Get, sellerUrl + "/dashboard/" + sellerId);
        message.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
        var resp = this.httpClient.Send(message);
        return resp.IsSuccessStatusCode;
    }
}