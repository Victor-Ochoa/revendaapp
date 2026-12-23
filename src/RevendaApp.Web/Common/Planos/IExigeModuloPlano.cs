using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Common.Planos;

/// <summary>
/// Marca um comando/consulta como pertencente a um módulo comercial. O
/// <see cref="AssinaturaBehavior{TMessage,TResponse}"/> recusa a mensagem quando o plano da empresa
/// não libera <see cref="Modulo"/>.
/// </summary>
/// <remarks>
/// A marca fica na <b>mensagem</b> (e não no handler) de propósito: o pipeline do Mediator vê a
/// mensagem, não o handler, e assim a checagem é automática e não pode ser esquecida no handler.
/// </remarks>
public interface IExigeModuloPlano
{
    /// <summary>Módulo comercial exigido por esta mensagem.</summary>
    ModuloPlano Modulo { get; }
}