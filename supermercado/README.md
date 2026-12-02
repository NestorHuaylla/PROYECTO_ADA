# Supermercado SCM — Torre de Control (Producción y Proveedores)

Sistema de gestión de cadena de suministro B2B (OCS, MRP, Scoring Multicriterio SRM, Programación EDD, Cola Min-Heap FEFO, Calidad/CAPA y Despacho GS1 SSCC-18 / ASN).

## Estructura del Proyecto
- `backend/`: API REST en **ASP.NET Core (.NET 10)** con **Clean Architecture**, **Dapper** y **SQL Server 2022**.
- `frontend/`: SPA en **React 19 + Vite + Tailwind CSS + Three.js**.

## Variables de Entorno

### Backend (.NET)
- **Desarrollo local (`user-secrets`):**
  ```bash
  cd backend/src/SupermercadoSCM.Api
  dotnet user-secrets init
  dotnet user-secrets set 'ConnectionStrings:SqlServer' 'Server=127.0.0.1,1433;Database=SupermercadoSCM;User Id=sa;Password=TU_CLAVE;TrustServerCertificate=True;Encrypt=False;'
  ```
- **Producción / Docker:**
  - `ConnectionStrings__SqlServer`: Cadena de conexión hacia SQL Server 2022.
  - `Cors__AllowedOrigins__0`: Dominio público del frontend (ej. `https://tu-dominio.com`).

### Frontend (Vite)
- `.env.development`: `VITE_API_URL=http://localhost:5000/api`
- `.env.production`: `VITE_API_URL=https://api.tu-dominio.com/api`

## Ejecución Local y Pruebas

```bash
# 1. Pruebas y API Backend (Puerto 5000)
cd backend
dotnet test
dotnet run --project src/SupermercadoSCM.Api

# 2. Pruebas y Web Frontend (Puerto 3000)
cd ../frontend
npm install
npm test
npm run dev
```