namespace FiscaBT.Api.Models;

public record Pagina<T>(int Total, int Page, int PageSize, List<T> Items, decimal TotalMonto = 0m);
