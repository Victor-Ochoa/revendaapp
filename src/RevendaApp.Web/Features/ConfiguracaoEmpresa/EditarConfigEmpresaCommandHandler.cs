using FluentValidation;

using Mediator;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Empresas;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.ConfiguracaoEmpresa;

/// <summary>
/// Edita os dados de cadastro da <b>própria</b> empresa do usuário e grava um
/// <see cref="RegistroAuditoria"/> com o resumo "antes → depois".
/// </summary>
/// <remarks>
/// <para>
/// <b>Tenant:</b> a empresa vem de <see cref="ITenantContext.EmpresaIdRequerida"/> — é a primeira
/// instrução do handler. No modo central (super admin sem empresa) ela lança e nada é gravado: esta
/// tela não edita empresa por id.
/// </para>
/// <para>
/// <b>Autorização:</b> além da política de rota (<c>ApenasAdmin</c>), o handler chama
/// <see cref="IUsuarioAutenticado.RequerAdminAsync"/> — este é o limite real de segurança.
/// </para>
/// <para>
/// <b>Atomicidade da auditoria:</b> o registro é adicionado ao <b>mesmo</b>
/// <see cref="AppDbContext"/> e persistido no <b>mesmo</b> <c>SaveChangesAsync</c> da edição. Uma
/// edição que falhe (domínio ou banco) não grava nem a alteração nem a auditoria.
/// </para>
/// <para>
/// <b>Identificador imutável:</b> <see cref="Empresa.AtualizarDados"/> não o altera e o comando não
/// tem o campo. <b>Sem inativação:</b> o comando não expõe <c>Ativo</c>.
/// </para>
/// </remarks>
public sealed class EditarConfigEmpresaCommandHandler(
    AppDbContext db,
    ITenantContext tenant,
    IUsuarioAutenticado usuarioAutenticado,
    IAssinaturaContext assinatura,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<EditarConfigEmpresaCommand, bool>
{
    public async ValueTask<bool> Handle(EditarConfigEmpresaCommand command, CancellationToken cancellationToken)
    {
        await assinatura.ObterAsync(cancellationToken);

        // Primeira instrução: exige empresa selecionada (modo central não edita empresa).
        var empresaId = tenant.EmpresaIdRequerida("editar a empresa");

        // Limite real de segurança: a política da rota não basta.
        await usuarioAutenticado.RequerAdminAsync(cancellationToken);

        // Cliente de portaria é recurso do plano Ouro. Só bloqueia quando a empresa TENTA configurar
        // um cliente — salvar nome/cor/logo continua livre em qualquer plano. A mensagem cita o
        // plano mínimo pela mesma fonte única do AssinaturaBehavior.
        if (command.ClientePortariaId is not null && !assinatura.PermiteModulo(ModuloPlano.ClientePortaria))
        {
            throw new InvalidOperationException(
                "O cliente de portaria está disponível a partir do plano Ouro. "
                + "Fale com o suporte para fazer o upgrade.");
        }

        // `Empresas` não tem filtro global, mas a busca é pelo id do próprio tenant.
        var empresa = await db.Set<Empresa>()
            .FirstOrDefaultAsync(e => e.Id == empresaId, cancellationToken);

        if (empresa is null)
        {
            return false;
        }

        // O cliente de portaria é validado AQUI (não no validador): a checagem precisa do DbSet
        // filtrado pelo tenant e precisa ser a MESMA consulta que resolve o nome para a auditoria.
        // Aceitar um id que não existe nesta empresa faria o relatório filtrar por um cliente de
        // outro tenant — e `Empresas` não tem filtro global para barrar isso por FK.
        var nomePortariaAntes = await NomeDoClientePortariaAsync(empresa.ClientePortariaId, cancellationToken);
        if (command.ClientePortariaId is { } portariaId)
        {
            var nome = await NomeDoClientePortariaAsync(portariaId, cancellationToken);
            if (nome is null)
            {
                throw new ValidationException(
                    [new FluentValidation.Results.ValidationFailure(
                        nameof(command.ClientePortariaId), "Cliente de portaria não encontrado nesta empresa.")]);
            }
        }

        var antes = DescritorDeAlteracoesEmpresa.Retratar(empresa, nomePortariaAntes);

        // Identificador não é passado de propósito: é imutável após a criação.
        // A UF é normalizada AQUI (único ponto de escrita desta tela): o formulário e a API não
        // impõem caixa, e "sp" gravado como veio viraria uma UF diferente de "SP" em qualquer
        // comparação/relatório futuro. A coluna é `character varying(2)`; a regra do validador já
        // garante 2 letras ASCII, então `ToUpperInvariant` não muda o tamanho.
        empresa.AtualizarDados(
            command.Nome,
            command.Cnpj,
            command.Endereco,
            command.Numero,
            command.Cep,
            command.Bairro,
            command.Cidade,
            command.Estado,
            command.Telefones,
            command.CorPrimaria,
            command.Logo);

        // Chamada separada de propósito: AtualizarDados é compartilhado com a central, que não
        // conhece a portaria. Ver o comentário em Empresa.DefinirClientePortaria.
        empresa.DefinirClientePortaria(command.ClientePortariaId);

        var nomePortariaDepois = await NomeDoClientePortariaAsync(empresa.ClientePortariaId, cancellationToken);
        var detalhes = DescritorDeAlteracoesEmpresa.Descrever(
            antes, DescritorDeAlteracoesEmpresa.Retratar(empresa, nomePortariaDepois));

        // Sem alteração não há evento (mesmo critério da central).
        if (detalhes is null)
        {
            return true;
        }

        var (usuarioNome, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);

        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuarioNome,
            RegistroAuditoria.Acoes.ConfigEmpresaEditada,
            detalhes,
            RegistroAuditoria.Origens.App));

        // Um único SaveChanges: edição + auditoria na mesma transação implícita.
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Nome do cliente na empresa do tenant, ou <c>null</c> quando o id não existe aqui (inclui o
    /// caso de cliente de outra empresa: o filtro global o esconde).
    /// </summary>
    private async Task<string?> NomeDoClientePortariaAsync(Guid? clienteId, CancellationToken cancellationToken)
    {
        if (clienteId is not { } id)
        {
            return null;
        }

        return await db.Clientes
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => c.Nome)
            .FirstOrDefaultAsync(cancellationToken);
    }
}