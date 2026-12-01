using SupermercadoSCM.Domain.Enums;

namespace SupermercadoSCM.Domain.StateMachines;

public static class OrderStateMachine
{
    private static readonly Dictionary<string, HashSet<string>> AllowedTransitions = new()
    {
        [OrderStatuses.Recibida] = [OrderStatuses.Validada, OrderStatuses.Rechazada, OrderStatuses.Cancelada],
        [OrderStatuses.Validada] = [OrderStatuses.Confirmada, OrderStatuses.Planificada, OrderStatuses.Bloqueada, OrderStatuses.Cancelada],
        [OrderStatuses.Confirmada] = [OrderStatuses.Planificada, OrderStatuses.Bloqueada, OrderStatuses.Cancelada],
        [OrderStatuses.Planificada] = [OrderStatuses.EnProduccion, OrderStatuses.Bloqueada, OrderStatuses.Cancelada],
        [OrderStatuses.EnProduccion] = [OrderStatuses.ListaParaDespacho, OrderStatuses.Bloqueada],
        [OrderStatuses.ListaParaDespacho] = [OrderStatuses.AsnEnviado, OrderStatuses.Bloqueada],
        [OrderStatuses.AsnEnviado] = [OrderStatuses.Despachada, OrderStatuses.Bloqueada],
        [OrderStatuses.Despachada] = [OrderStatuses.Cerrada],
        [OrderStatuses.Bloqueada] = [OrderStatuses.Validada, OrderStatuses.Planificada, OrderStatuses.ListaParaDespacho, OrderStatuses.Cancelada],
        [OrderStatuses.Cerrada] = [],
        [OrderStatuses.Rechazada] = [],
        [OrderStatuses.Cancelada] = []
    };

    public static bool CanTransition(string currentStatus, string nextStatus)
    {
        return AllowedTransitions.TryGetValue(currentStatus, out var validNext)
               && validNext.Contains(nextStatus);
    }

    public static void EnsureValidTransition(string orderCode, string currentStatus, string nextStatus)
    {
        if (!CanTransition(currentStatus, nextStatus))
        {
            throw new InvalidOperationException(
                $"Transición inválida en orden {orderCode}: no se puede pasar de '{currentStatus}' a '{nextStatus}'."
            );
        }
    }
}
