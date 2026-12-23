using Mediator;

using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Common.Behaviors;

/// <summary>
/// Pipeline behavior que aplica as regras comerciais da assinatura a <b>toda</b> mensagem do
/// Mediator:
/// <list type="number">
///   <item>comando (<see cref="ICommand{TResponse}"/>) é recusado quando a assinatura está vencida
///   (somente leitura) — exceto os marcados com <see cref="IIsentoDeAssinaturaVencida"/>, que
///   devolvem acesso em vez de operar o negócio (ex.: "Voltar à central");</item>
///   <item>mensagem que implementa <see cref="IExigeModuloPlano"/> é recusada quando o plano não
///   libera o módulo.</item>
/// </list>
/// </summary>
/// <remarks>
/// <para>
/// Fica no <b>pipeline</b> (e não num interceptor do <c>SaveChanges</c>) porque o interceptor é
/// síncrono e teria de consultar o banco dentro do save; aqui a consulta é assíncrona e acontece uma
/// vez por escopo (<see cref="AssinaturaContext"/> memoiza a empresa).
/// </para>
/// <para>
/// É o behavior mais <b>interno</b> (registrado por último): um formulário inválido continua
/// mostrando os erros de campo mesmo com a assinatura vencida, e a assinatura é o último portão
/// antes do handler.
/// </para>
/// </remarks>
public sealed class AssinaturaBehavior<TMessage, TResponse>(IAssinaturaContext assinatura)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : notnull, IMessage
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        await assinatura.ObterAsync(cancellationToken);

        if (message is ICommand<TResponse> && !assinatura.PodeEscrever
            && message is not IIsentoDeAssinaturaVencida)
        {
            throw new InvalidOperationException(
                "A assinatura desta empresa está vencida. O sistema está em somente leitura; "
                + "regularize o pagamento com o suporte para voltar a registrar operações.");
        }

        if (message is IExigeModuloPlano exige && !assinatura.PermiteModulo(exige.Modulo))
        {
            throw new InvalidOperationException(
                $"O recurso '{RotuloModulo(exige.Modulo)}' está disponível a partir do plano "
                + $"{PlanoDefinicao.Nome(PlanoMinimo(exige.Modulo))}. Fale com o suporte para fazer o upgrade.");
        }

        return await next(message, cancellationToken);
    }

    /// <summary>Menor plano que libera o módulo — para a mensagem dizer o plano certo.</summary>
    private static PlanoAssinatura PlanoMinimo(ModuloPlano modulo) =>
        PlanoDefinicao.Todos.First(definicao => definicao.Permite(modulo)).Plano;

    private static string RotuloModulo(ModuloPlano modulo) => modulo switch
    {
        ModuloPlano.Fiado => "Fiado",
        ModuloPlano.Vasilhames => "Vasilhames",
        ModuloPlano.Recorrencia => "Recompra",
        ModuloPlano.RelatorioPeriodo => "Relatório por período",
        ModuloPlano.Despesas => "Despesas",
        ModuloPlano.ClientePortaria => "Cliente de portaria",
        ModuloPlano.Vendas => "Vendas",
        ModuloPlano.Clientes => "Clientes",
        ModuloPlano.Estoque => "Estoque",
        ModuloPlano.Dashboard => "Dashboard",
        _ => modulo.ToString(),
    };
}