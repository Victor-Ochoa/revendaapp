namespace RevendaApp.Web.Common.Planos;

/// <summary>
/// Marca um comando que <b>não</b> é bloqueado pela assinatura vencida (somente leitura).
/// </summary>
/// <remarks>
/// <para>
/// Existe para os comandos que <b>devolvem acesso</b> em vez de operar o negócio da empresa — hoje
/// só <c>VoltarCentralCommand</c>. Sem ele, o super admin que entrou como uma empresa vencida fica
/// preso: não pode escrever (correto) e nem voltar à central para regularizar o pagamento (errado),
/// porque a volta também é um <c>ICommand</c> e o <c>AssinaturaBehavior</c> recusava todos.
/// </para>
/// <para>
/// A isenção cobre <b>apenas</b> a regra de assinatura vencida. Um comando isento que também
/// implemente <see cref="IExigeModuloPlano"/> continua sujeito à regra do plano — a marca não é
/// passe livre.
/// </para>
/// <para>
/// Use com parcimônia: qualquer comando isento é uma exceção ao "vencida = somente leitura".
/// Ele não deve tocar dados de domínio da empresa.
/// </para>
/// </remarks>
public interface IIsentoDeAssinaturaVencida;