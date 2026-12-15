# FiscaBT - Sistema de Facturación

Sistema web para gestionar clientes, facturas y reportes con roles de usuario.

## Stack
- .NET 8 / C#
- Entity Framework Core
- JWT para autenticación
- HTML + CSS + JavaScript para el frontend

## Como correrlo
dotnet run

Frontend: http://localhost:5111/
Swagger: http://localhost:5111/swagger

## Usuarios de prueba
Admin - admin@test.com - Admin123!
Usuario - prueba@test.com - Prueba123!

## Endpoints
POST /api/Auth/register - Registro
POST /api/Auth/login - Login, regresa JWT
POST /api/Auth/make-admin - Hacer Admin
GET /api/Clientes - Listar clientes
POST /api/Facturas - Crear factura, calcula IVA 16% y Total
DELETE /api/Facturas/id - Solo Admin
GET /api/Reportes/total-por-cliente
GET /api/Reportes/total-por-mes?anio=2026
GET /api/Reportes/resumen

## Frontend
En src/FiscaBT.Api/wwwroot/ - Login, Dashboard con reportes, Clientes y Facturas con calculo de IVA en vivo.
