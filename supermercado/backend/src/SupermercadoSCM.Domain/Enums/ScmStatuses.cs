namespace SupermercadoSCM.Domain.Enums;

public static class OrderStatuses
{
    public const string Recibida = "RECIBIDA";
    public const string Validada = "VALIDADA";
    public const string Confirmada = "CONFIRMADA";
    public const string Planificada = "PLANIFICADA";
    public const string EnProduccion = "EN_PRODUCCION";
    public const string ListaParaDespacho = "LISTA_PARA_DESPACHO";
    public const string AsnEnviado = "ASN_ENVIADO";
    public const string Despachada = "DESPACHADA";
    public const string Cerrada = "CERRADA";
    public const string Rechazada = "RECHAZADA";
    public const string Bloqueada = "BLOQUEADA";
    public const string Cancelada = "CANCELADA";
}

public static class SupplierStatuses
{
    public const string Pendiente = "PENDIENTE";
    public const string Homologado = "HOMOLOGADO";
    public const string Bloqueado = "BLOQUEADO";
    public const string Inactivo = "INACTIVO";
}

public static class BatchQaStatuses
{
    public const string EnInspeccion = "EN_INSPECCION";
    public const string Liberado = "LIBERADO";
    public const string Bloqueado = "BLOQUEADO";
    public const string Rechazado = "RECHAZADO";
    public const string Vencido = "VENCIDO";
    public const string Agotado = "AGOTADO";
    public const string Despachado = "DESPACHADO";
}

public static class ProductionStatuses
{
    public const string Planificada = "PLANIFICADA";
    public const string Liberada = "LIBERADA";
    public const string EnProceso = "EN_PROCESO";
    public const string Pausada = "PAUSADA";
    public const string Terminada = "TERMINADA";
    public const string Cancelada = "CANCELADA";
}

public static class RequisitionStatuses
{
    public const string Abierta = "ABIERTA";
    public const string Cotizada = "COTIZADA";
    public const string Aprobada = "APROBADA";
    public const string ConvertidaOcp = "CONVERTIDA_OCP";
    public const string Cancelada = "CANCELADA";
}

public static class InspectionResults
{
    public const string Pendiente = "PENDIENTE";
    public const string Aprobado = "APROBADO";
    public const string Rechazado = "RECHAZADO";
    public const string Condicionado = "CONDICIONADO";
}
