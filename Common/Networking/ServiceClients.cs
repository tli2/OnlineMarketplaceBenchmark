using Common.Entities;
using Common.Requests;
using Common.Workload.CustomerWorker;
using Common.Workload.Delivery;
using Common.Workload.Seller;
using Newtonsoft.Json;

namespace Common.Networking;

public class ServiceResult
{
    // TODO(Tianyu): Add more if necessary
    public string ErrorMessage { get; }
    public bool IsSuccess { get; } // safe-to-log message
    protected ServiceResult(bool isSuccess, string errorMessage)
    {
        ErrorMessage = errorMessage;
        IsSuccess = isSuccess;
    }

    public static ServiceResult Success() => new(true, null);

    public static ServiceResult FailureWithMessage(string message) => new(false, message);
    
    public static ServiceResult ResultFromHttpResponse(HttpResponseMessage resp)
    {
        return resp.IsSuccessStatusCode ? Success() : FailureWithMessage($"error code: {resp.StatusCode}, {resp.ReasonPhrase}");   
    }
}

public class ServiceResult<T> : ServiceResult
{
    public T Value { get; }

    protected ServiceResult(bool isSuccess, string message, T value)
        : base(isSuccess, message)
    {
        Value = value;
    }

    public static ServiceResult<T> Success(T value) => new(true, null, value);
    public new static ServiceResult<T> FailureWithMessage(string message) => new(false, message, default);
}

public interface ICartServiceClient
{
    public ServiceResult AddToCart(int customerId, CartItem item);

    public ServiceResult Seal(int customerId);

    public ServiceResult Checkout(int customerId, CustomerCheckout checkoutInfo);

    public ServiceResult<List<CartItem>> GetCartItems(int customerId, string tid);
}

public interface IDeliveryServiceClient
{
    public ServiceResult Update(string tid);
}

public interface ISellerServiceClient
{
    public ServiceResult UpdatePrice(PriceUpdate priceUpdate);

    public ServiceResult UpdateProduct(Product product);

    public ServiceResult QueryDashboard(int sellerId);
}

public interface IServiceClientFactory {
    public ICartServiceClient CreateCartServiceClient(CustomerWorkerConfig config);
    public IDeliveryServiceClient CreateDeliveryServiceClient(DeliveryWorkerConfig config);
    public ISellerServiceClient CreateSellerServiceClient(SellerWorkerConfig config);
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

    public ServiceResult AddToCart(int customerId, CartItem item)
    {
        var payload = HttpUtils.BuildPayload(JsonConvert.SerializeObject(item));
        HttpRequestMessage message = new(HttpMethod.Patch, string.Format(this.baseAddCartUrl, customerId));
        message.Content = payload;
        var resp = httpClient.Send(message, HttpCompletionOption.ResponseHeadersRead);
        return ServiceResult.ResultFromHttpResponse(resp);
    }

    public ServiceResult Seal(int customerId)
    {
        var message = new HttpRequestMessage(HttpMethod.Patch, string.Format(baseSealCartUrl, customerId));
        var resp = httpClient.Send(message);
        return ServiceResult.ResultFromHttpResponse(resp);
    }

    public ServiceResult Checkout(int customerId, CustomerCheckout checkoutInfo)
    {
        var payload = HttpUtils.BuildPayload(JsonConvert.SerializeObject(checkoutInfo));
        var request = new HttpRequestMessage(HttpMethod.Post,  string.Format(baseCheckoutUrl, customerId));
        request.Content = payload;
        var resp = httpClient.Send(request);
        return ServiceResult.ResultFromHttpResponse(resp);
    }
    
    public ServiceResult<List<CartItem>> GetCartItems(int customerId, string tid)
    {
        var url = cartUrl + "/" + customerId + "/history/" + tid;
        var resp = httpClient.Send(new(HttpMethod.Get, url));
        if (!resp.IsSuccessStatusCode) return ServiceResult<List<CartItem>>.FailureWithMessage($"Failed to get cart items, status code: {resp.StatusCode}, {resp.ReasonPhrase}");
        using var reader = new StreamReader(resp.Content.ReadAsStream());
        return ServiceResult<List<CartItem>>.Success(JsonConvert.DeserializeObject<List<CartItem>>(reader.ReadToEnd()));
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

    public ServiceResult Update(string tid)
    {
        var message = new HttpRequestMessage(HttpMethod.Patch, shipmentUrl + "/" + tid);
        var resp = httpClient.Send(message);
        return ServiceResult.ResultFromHttpResponse(resp);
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

    public ServiceResult UpdatePrice(PriceUpdate priceUpdate)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, productUrl);
        request.Content = HttpUtils.BuildPayload(JsonConvert.SerializeObject(priceUpdate));
        var resp = httpClient.Send(request, HttpCompletionOption.ResponseHeadersRead);
        return ServiceResult.ResultFromHttpResponse(resp);
    }
    
    public ServiceResult UpdateProduct(Product product)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, productUrl);
        request.Content = HttpUtils.BuildPayload(JsonConvert.SerializeObject(product));
        var resp = httpClient.Send(request, HttpCompletionOption.ResponseHeadersRead);
        return ServiceResult.ResultFromHttpResponse(resp);
    }
    
    public ServiceResult QueryDashboard(int sellerId)
    {
        HttpRequestMessage message = new(HttpMethod.Get, sellerUrl + "/dashboard/" + sellerId);
        message.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
        var resp = this.httpClient.Send(message);
        return ServiceResult.ResultFromHttpResponse(resp);
    }
}

public class HttpServiceClientFactory : IServiceClientFactory
{
    private readonly IHttpClientFactory httpClientFactory;

    public HttpServiceClientFactory(IHttpClientFactory httpClientFactory)
    {
        this.httpClientFactory = httpClientFactory;   
    }

    public ICartServiceClient CreateCartServiceClient(CustomerWorkerConfig config) => new HttpCartServiceClient(httpClientFactory.CreateClient(), config.cartUrl);

    public IDeliveryServiceClient CreateDeliveryServiceClient(DeliveryWorkerConfig config) => new HttpDeliveryServiceClient(httpClientFactory.CreateClient(), config.shipmentUrl);

    public ISellerServiceClient CreateSellerServiceClient(SellerWorkerConfig config) => new HttpSellerServiceClient(httpClientFactory.CreateClient(), config.productUrl, config.sellerUrl);
}