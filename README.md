# API Aggregator Service (.NET 10 / ASP.NET Core)

## Overview
The APIAggregator is an ASP.NET Core Web API that consolidates data from multiple external APIs into a single endpoint.  
The code is organized by feature (vertical slices). New providers can be added without modifying the aggregation logic.

### Integrated APIs
- **IPStack API**: Determines city/country based on IP geolocation
- **OpenWeatherMap API**: Provides current weather data
- **OpenWeatherMap Air Pollution API**: Provides air quality index and pollutant data
- **USGS Earthquake Catalog**: Provides recent earthquakes near the location. No API key needed

## Requirements and Design Choices

| Requirement | How it is met |
|---|---|
| Combine several external APIs in one endpoint | Providers implement `ILocationDataProvider` and run in parallel |
| Filter and sort results | Applied to providers whose items implement `IFilterable`, such as earthquakes |
| Keep working when an external API fails | Retry, timeout and circuit breaker with `Microsoft.Extensions.Http.Resilience`. The other providers still return their data |
| Avoid repeated external calls | Responses are cached in Redis |
| Request statistics for each API | Kept in memory: total requests, one average response time, and the number of fast, average and slow requests |
| Log performance anomalies | A background service checks every minute and logs when the last 5 minutes are more than 50% slower than the overall average, and when this ends |
| Secure the API | JWT bearer tokens. Aggregation needs the `aggregation.read` scope and statistics the `admin` role |
| Limit requests | 60 per minute for each user, or for each IP address without a valid token. Change it with `RateLimiting__RequestsPerMinute` |
| Consistent errors | `ProblemDetails` for every error, with a `traceId` |

---

## API Endpoints

### Get Aggregated Data
Retrieves aggregated location-based data from multiple external APIs.

**Endpoint:** `GET /api/aggregation`

**Query Parameters:**
| Parameter | Type | Required | Default | Description |
|-----------|------|----------|---------|-------------|
| `ip` | string | No | Auto-detect | IP address to geolocate. If not provided, attempts to detect from request. |
| `category` | string | No | null | Filter results by category (for providers implementing IFilterable) |
| `sortBy` | string | No | null | `CreatedAt`, `Category` or `Relevance` (for providers implementing IFilterable). Newest first when omitted |
| `descending` | boolean | No | false | Sort order when `sortBy` is set (true = descending, false = ascending) |

**Example Requests:**
```bash
# Get data for specific IP
GET /api/aggregation?ip=8.8.8.8

# Auto-detect IP (uses fallback in development)
GET /api/aggregation

# With filtering and sorting
GET /api/aggregation?ip=1.1.1.1&category=Sports&sortBy=CreatedAt&descending=true
```

**Response Format (200 OK):**
```json
{
  "city": "Mountain View",
  "country": "United States",
  "latitude": 37.386,
  "longitude": -122.084,
  "data": {
    "Weather": {
      "temperature": 18.5,
  "description": "Clear sky",
      "humidity": 65,
      "pressure": 1013
    },
    "AirQuality": {
      "aqi": 2,
      "co": 201.94,
      "no2": 0.45,
    "o3": 68.66,
      "pm2_5": 0.5,
  "pm10": 0.59
    }
  }
}
```

**Error Responses:**
- `400 Bad Request` - Invalid IP address or unable to determine IP
- `401 Unauthorized` - The token is missing, expired or not valid
- `403 Forbidden` - The token does not allow this request
- `429 Too Many Requests` - Over the limit. `Retry-After` says how many seconds to wait
- `502 Bad Gateway` - The geolocation API failed or has no location for this IP
- `500 Internal Server Error` - Unexpected server error

Errors use the standard `ProblemDetails` format and include a `traceId` that matches the server logs.

---

**Filtering and sorting**

Earthquakes can be filtered by `category` (`Minor`, `Light`, `Moderate` or `Strong`) and sorted:

```bash
GET /api/aggregation?ip=8.8.8.8&category=Light&sortBy=Relevance&descending=true
```

### Get API Statistics
Retrieves performance statistics for all external API calls, including total requests, average response times, and performance distribution.

**Endpoint:** `GET /api/statistics`

**Query Parameters:** None

**Example Requests:**
```bash
# Get current statistics
GET /api/statistics
```

**Response Format (200 OK):**
```json
{
  "statistics": [
    {
      "apiName": "IpStack",
      "totalRequests": 150,
      "averageResponseTime": 245.5,
      "performanceBuckets": {
        "fast": 30,
    "average": 80,
        "slow": 40
}
    },
    {
  "apiName": "Weather",
      "totalRequests": 150,
    "averageResponseTime": 180.2,
      "performanceBuckets": {
        "fast": 50,
 "average": 70,
    "slow": 30
      }
    },
    {
      "apiName": "AirQuality",
      "totalRequests": 120,
   "averageResponseTime": 90.5,
      "performanceBuckets": {
        "fast": 75,
  "average": 35,
        "slow": 10
      }
    }
  ]
}
```

**Performance Buckets:**
- **Fast**: Response time < 200ms
- **Average**: Response time between 200ms - 500ms
- **Slow**: Response time > 500ms

**Notes:**
- Statistics are tracked in-memory and reset on application restart
- Automatically tracks all external API calls via `StatisticsTrackingHandler`

---

## Setup & Configuration

### Requirements
- .NET 10 SDK
- Docker with Compose 2.24 or later
- Redis (handled by Docker Compose)
- API keys:
  - [IPStack](https://ipstack.com/) - Free tier: 100 requests/month
  - [OpenWeatherMap](https://openweathermap.org/api) - Free tier: 1000 requests/day

### 1. Clone
```bash
git clone https://github.com/anastasiosm/APIAggregator.git
cd APIAggregator/src
```

### 2. Configure API Keys

Use your own keys. Both services offer free ones, and a new OpenWeatherMap key can take up to 2 hours to become active.

**With Docker Compose:** copy the example file and fill in the keys.
```bash
cp .env.example .env
```

**With `dotnet run` or Visual Studio:** use user secrets.
```bash
dotnet user-secrets set "ExternalAPIs:IPStack:ApiKey" "YOUR_KEY" --project APIAggregator.API
dotnet user-secrets set "ExternalAPIs:OpenWeatherMap:ApiKey" "YOUR_KEY" --project APIAggregator.API
```

Do not put keys in `appsettings.json`, because Git tracks that file. See [ADR 0001](docs/adr/0001-secrets-management.md) for how secrets would be handled in production.

### 3. Create a Token

Every endpoint needs a JWT. The API does not issue tokens, so for development create one with the .NET SDK:

```bash
dotnet user-jwts create --project APIAggregator.API --scope aggregation.read --role admin --output token
```

In Swagger UI, press **Authorize** and paste it. Without `--role admin`, the statistics endpoint returns `403`.

The command adds the development issuer to `appsettings.Development.json`. Do not commit that change.

**With Docker Compose**, the container cannot read your user secrets. Run this as well, and copy the key to `.env` as shown in `.env.example`:

```bash
dotnet user-jwts key --project APIAggregator.API
```

In production, set `Authentication__Schemes__Bearer__Authority` and `Authentication__Schemes__Bearer__ValidAudiences__0` to your identity provider and API. See [ADR 0002](docs/adr/0002-token-authentication.md).

---

## Running the Application

### Option 1: Docker Compose (Recommended for Production Testing)

**Start all services** (API, Redis, Redis Commander):
```bash
cd src
docker compose up -d --build
```

**Access the application:**
- API: http://localhost:8080
- Swagger UI: http://localhost:8080/swagger
- Redis Commander: http://localhost:8082

**View logs:**
```bash
# All services
docker compose logs -f

# Specific service
docker compose logs -f api
docker compose logs -f redis
```

**Stop services:**
```bash
docker compose down

# Remove volumes (clears Redis data)
docker compose down -v
```

---

### Option 2: Local Development (F5 Debugging)

For debugging with Visual Studio or VS Code:

**1. Start only Redis and Redis Commander:**
```bash
cd src
docker compose up -d redis redis-commander
```

**2. Verify Redis is running:**
```bash
docker compose ps
```

**3. Run the API locally:**
```bash
# CLI
dotnet run --project APIAggregator.API --launch-profile http

# Or press F5 in Visual Studio
```

**4. Access the application:**
- API: http://localhost:5098
- Swagger UI: http://localhost:5098/swagger
- Redis Commander: http://localhost:8082

---



## Docker Configuration

### docker-compose.yml Structure

```yaml
services:
  api:
    # .NET 10 Web API
    # Depends on Redis for caching
    
  redis:
    # Redis server for distributed caching
    # Exposed on port 6379
    # Data persisted in volume
    
  redis-commander:
    # Redis management UI
    # Access at http://localhost:8082
```

### Environment Variables in Docker

The `docker-compose.yml` sets these environment variables:
- `ASPNETCORE_ENVIRONMENT=Development`
- `ConnectionStrings__Redis=redis:6379`

API keys come from the optional `.env` file.

---

## Redis Caching

### Cache Configuration

- **Cache Key Format**: `APIAggregator_Aggregated:{ip}`, plus `:category={category}` and `:sort={field}:{asc|desc}` when used
- **Expiration**: 5 minutes after the data was fetched
- **Location**: The location of each IP address is kept for 24 hours in `APIAggregator_Location:{ip}`, to save IPStack requests
- **Behavior**: 
  - First request: Fetches from external APIs and caches result
  - Subsequent requests (within 5 min): Returns cached data
  - After expiration: Fetches fresh data and updates cache

### When a Provider Fails

Its last value from the past hour is returned, and its name is listed in `staleData`. Without such a value, its entry in `data` is `null`. The other providers are not affected.

If the location API fails, the last complete response for the same query is returned in the same way. Without one, the result is `502 Bad Gateway`.

These responses are cached for only 30 seconds.

### Viewing Cached Data

1. Open Redis Commander: http://localhost:8082
2. Click on "Add Redis Database" (first time only):
   - Host: `redis` (or `localhost` if running locally)
   - Port: `6379`
   - Database Alias: `APIAggregator`
3. Browse keys starting with `APIAggregator_`
4. Click on a key to view the cached JSON data

### Cache Management

**Clear specific cache entry:**
```bash
# Via Redis Commander UI - click Delete button

# Via Redis CLI
docker exec -it redis redis-cli
> DEL APIAggregator_Aggregated:8.8.8.8 APIAggregator_Location:8.8.8.8
```

**Clear all cache:**
```bash
docker exec -it redis redis-cli FLUSHALL
```

---

## Testing the API

### Using Swagger UI
1. Navigate to http://localhost:8080/swagger
2. Expand the `/api/aggregation` endpoint
3. Click "Try it out"
4. Enter parameters (optional)
5. Click "Execute"



### Performance Testing (Cache vs No Cache)

```powershell
# First request (no cache) - slower
Measure-Command { Invoke-RestMethod -Uri "http://localhost:8080/api/aggregation?ip=1.1.1.1" }

# Second request (cached) - much faster
Measure-Command { Invoke-RestMethod -Uri "http://localhost:8080/api/aggregation?ip=1.1.1.1" }
```

Expected results:
- First request: ~1-2 seconds (external API calls)
- Cached request: ~50-200ms (from Redis)

---

## Automated Checks

GitHub runs these files by itself. Nothing needs to be started by hand.

| File | What it does | When |
|---|---|---|
| `.github/workflows/ci.yml` | Builds the code, runs the tests, saves a coverage report, and starts the API in Docker with a real Redis | Every pull request and every change to `main` |
| `.github/workflows/codeql.yml` | Scans the C# code for security problems. Results are in the **Security** tab | Every pull request, every change to `main`, and once a week |
| `.github/dependabot.yml` | Opens pull requests that update NuGet packages, Docker images and GitHub Actions | Once a week |

---

## Running behind a Proxy

`X-Forwarded-For` is ignored unless the request comes from a trusted proxy. Only loopback is trusted by default. To trust your own proxy, set its address or network:

```bash
TrustedProxies__Addresses__0=203.0.113.10
TrustedProxies__Networks__0=10.0.0.0/8
```

---

## Architecture

### Project Structure
```
APIAggregator/
├── src/
│   ├── APIAggregator.API/
│   │   ├── Extensions/               # Helper extensions (filtering, sorting)
│   │   ├── Features/
│   │   │   ├── Aggregation/          # Main aggregation logic
│   │   │   ├── AirQuality/           # Air Quality API client implementation
│   │   │   ├── Earthquakes/          # Earthquakes API client implementation
│   │   │   ├── IpGeolocation/        # IP Geolocation API client implementation
│   │   │   └── Weather/              # Weather API client implementation
│   │   ├── Infrastructure/           # Redis cache, HTTP configuration
│   │   ├── Interfaces/               # Abstraction layer
│   │   ├── Middleware/               # Error handling
│   │   ├── appsettings.json          # Production config
│   │   ├── appsettings.Development.json  # Development config
│   │   ├── Dockerfile
│   │   └── Program.cs                # App configuration & DI
│   ├── api-aggregator.sln
│   └── docker-compose.yml            # Container orchestration
└── README.md
```

### Key Design Patterns

**Strategy Pattern**: Each external API implements `ILocationDataProvider`
```csharp
public interface ILocationDataProvider
{
    string Name { get; }
    Task<object> GetDataAsync(double lat, double lon, CancellationToken ct);
}
```

**Open/Closed Principle**: Add new providers without modifying `AggregationService`

**Decorator Pattern**: `CachedAggregationService` adds caching around `AggregationService`

**Dependency Injection**: Classes receive their dependencies through the constructor, so tests can replace them

**Resilience Patterns**: The standard .NET resilience handler for retry, circuit breaker and timeout

---

## Troubleshooting

### Redis Connection Issues

**Symptom**: `TimeoutException: It was not possible to connect to the redis server(s)`

**Solutions:**
1. Verify Redis is running: `docker compose ps`
2. Check connection string matches environment:
   - Docker: `redis:6379`
   - Local: `localhost:6379`
3. Restart Redis: `docker restart redis`
4. Check Docker networks: `docker network inspect src_default`

### API Key Issues

**Symptom**: `401 Unauthorized` or `403 Forbidden` from external APIs

**Solutions:**
1. Verify the keys in `src/.env` (Docker) or with `dotnet user-secrets list --project APIAggregator.API` (local)
2. Check API quota limits (IPStack: 100/month, OpenWeatherMap: 1000/day)
3. Test keys directly: `curl "https://api.ipstack.com/8.8.8.8?access_key=YOUR_KEY"`





---

## Contributing

### Adding a New Provider

1. Create a new class implementing `ILocationDataProvider`:
```csharp
public class MyNewProvider : ILocationDataProvider
{
    public string Name => "MyProvider";
    
    public async Task<object> GetDataAsync(double lat, double lon, CancellationToken ct)
    {
        // Implementation
    }
}
```

2. Register in `Program.cs`:
```csharp
builder.Services.AddScoped<ILocationDataProvider, MyNewProvider>();
```

3. The aggregation service automatically discovers and calls it!
