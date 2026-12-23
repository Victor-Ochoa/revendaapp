using Mediator;

using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Central.VoltarCentral;

/// <summary>
/// "Voltar à central": encerra a impersonation e reemite o cookie do super admin que a iniciou.
/// </summary>
/// <remarks>
/// O comando <b>não</b> carrega o id do super admin: ele é lido exclusivamente da claim assinada
/// <c>SuperAdminOriginalId</c> do cookie (ver <see cref="VoltarCentralCommandHandler"/>). Aceitar o
/// id do corpo/query permitiria que qualquer usuário autenticado se tornasse super admin.
/// <para>
/// É <see cref="IIsentoDeAssinaturaVencida"/> de propósito: com a empresa impersonada vencida o
/// sistema está em somente leitura, mas a saída de emergência do super admin não pode ser bloqueada
/// — senão quem cobra fica preso dentro da empresa que precisa cobrar. O comando não toca dados de
/// domínio: só reemite o cookie do super admin original.
/// </para>
/// </remarks>
public sealed record VoltarCentralCommand : ICommand<VoltarCentralResult>, IIsentoDeAssinaturaVencida;