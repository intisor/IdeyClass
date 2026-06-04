# Intelligence Layer Setup

The browser app calls a local ASP.NET Core API so your OpenRouter key is not exposed in Blazor WebAssembly.

## 1. Create an OpenRouter key

Create an API key from the OpenRouter dashboard:

https://openrouter.ai/settings/keys

OpenRouter's official quickstart uses `POST https://openrouter.ai/api/v1/chat/completions` with `Authorization: Bearer <OPENROUTER_API_KEY>`. The optional attribution headers are `HTTP-Referer` and `X-OpenRouter-Title`.

## 2. Store the key locally

Run these from the repo root:

```powershell
dotnet user-secrets set "OpenRouter:ApiKey" "YOUR_OPENROUTER_KEY" --project IdeyClass.Api
dotnet user-secrets set "OpenRouter:Model" "openrouter/auto" --project IdeyClass.Api
```

You can replace `openrouter/auto` with a specific model slug from the OpenRouter model catalog. For cost control, choose a model marked free or set a spending limit on the key in OpenRouter.

## 3. Run both servers

Terminal 1:

```powershell
dotnet run --project IdeyClass.Api --urls http://localhost:5150
```

Terminal 2:

```powershell
dotnet run --project . --urls http://localhost:5113
```

Open the app:

http://localhost:5113

## 4. Expected behavior

If the key is configured, `Generate notes` uses OpenRouter and returns AI summaries, concepts, explanations, and markdown.

If the key is missing or OpenRouter fails, the API returns local fallback notes so development can continue.
