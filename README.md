# Parduotuve
Parduotuvės tinklapis, kuriame parduodami įvairūs nereikalingi daiktai.

## CI

GitHub Actions vykdo CI patikras kiekvienam pull request: sukompiliuoja .NET API,
paleidžia testus su PostgreSQL, o kliento gamybinį build ir lint tikrina atskiruose darbuose.


## Paleidimas

Paleisti monitoringui:
 - ```docker compose -d``` terminale iš projekto šakninio katalogo

Paleisti backend'ui:
```bash 
OTEL_SERVICE_NAME=eshop-api \
OTEL_EXPORTER_OTLP_METRICS_ENDPOINT=http://localhost:4317 \     
dotnet run --project EShop.Api                              # paleisti terminale iš projekto šakninio katalogo
```

Paleisti frontend'ui: 
```bash
cd EShop.Client
npm ci       # tik pirmą kartą arba pakeitus priklausomybes
npm run dev
```