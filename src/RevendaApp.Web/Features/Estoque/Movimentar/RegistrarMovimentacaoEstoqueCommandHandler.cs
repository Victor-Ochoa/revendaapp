using Mediator;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Estoque.Movimentar;

public sealed class RegistrarMovimentacaoEstoqueCommandHandler(AppDbContext db, ITenantContext tenant,
    IAssinaturaContext? assinatura = null,
    AuthenticationStateProvider? authStateProvider = null, IUsuarioAutenticado? usuarioAutenticado = null)
    : ICommandHandler<RegistrarMovimentacaoEstoqueCommand, bool>
{
    public async ValueTask<bool> Handle(RegistrarMovimentacaoEstoqueCommand command, CancellationToken cancellationToken)
    {
        // Exige empresa selecionada (o produto é localizado pelo filtro global do tenant).
        var empresaId = tenant.EmpresaIdRequerida("movimentar estoque");

        // Operação restrita a administradores (ver explicação em CadastrarProdutoCommandHandler).
        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var produto = await db.Produtos.FindAsync([command.ProdutoId], cancellationToken);
        if (produto is null)
        {
            return false;
        }

        // Toda validação da despesa do atalho roda ANTES de mexer no produto: o AppDbContext é
        // scoped ao circuito, o diálogo continua aberto depois do erro e a entidade rastreada
        // levaria a mutação adiante no próximo save (entrada gravada duas vezes com uma única
        // movimentação). Falhar aqui deixa o produto intocado.
        (Despesa Despesa, TipoDespesa Tipo)? despesaDaCompra = null;
        if (command.ValorDespesa is { } valorDespesa)
        {
            // O atalho da compra cria uma Despesa — módulo do plano Ouro. É uma condição sobre o
            // CONTEÚDO do comando (uma movimentação sem valor não cria despesa nenhuma), então a
            // checagem vive aqui e não no marcador estático IExigeModuloPlano: marcá-lo bloquearia
            // também a entrada comum de estoque, que é do plano Grátis.
            if (assinatura is not null)
            {
                await assinatura.ObterAsync(cancellationToken);
                if (!assinatura.PermiteModulo(ModuloPlano.Despesas))
                {
                    throw new InvalidOperationException(
                        "Lançar a despesa da compra está disponível a partir do plano Ouro. "
                        + "Registre a movimentação sem valor de despesa ou fale com o suporte para fazer o upgrade.");
                }
            }

            despesaDaCompra = await CriarDespesaDaCompraAsync(command, produto, valorDespesa, cancellationToken);
        }

        // Produto com controle de vasilhame: a entrada (compra) exige entrega de vazios ao fornecedor.
        // A guarda real (disponíveis suficientes) é feita no switch; aqui apenas documenta a intenção.
        // Fluxo atual: comprar cheios consome o mesmo número de vazios do depósito.

        int vasilhamesMovidos = 0;
        switch (command.Tipo)
        {
            case TipoMovimentacaoEstoque.Entrada:
                // Compra: entrega N vazios ao fornecedor e recebe N cheios. Para produto com
                // controle, exige que existam vasilhames disponíveis para entregar.
                if (produto.ControlaVasilhame && produto.QuantidadeVasilhames < command.Quantidade)
                {
                    throw new InvalidOperationException(
                        $"Vasilhames disponíveis insuficientes para a compra de {command.Quantidade} '{produto.Nome}': há apenas {produto.QuantidadeVasilhames}. Registre entrada manual de vazios antes de comprar cheios.");
                }

                produto.RegistrarEntrada(command.Quantidade);

                if (produto.ControlaVasilhame)
                {
                    // Cada cheio comprado exige a entrega de um vazio ao fornecedor.
                    produto.RegistrarSaidaVasilhame(command.Quantidade);
                    vasilhamesMovidos = command.Quantidade;
                }

                break;
            case TipoMovimentacaoEstoque.Saida:
                produto.RegistrarSaida(command.Quantidade);

                if (produto.ControlaVasilhame)
                {
                    // Saída manual (não venda): o vazio do produto acompanha o cheio (sai junto),
                    // não volta ao depósito. Vendas lidam com a troca no RegistrarVendaCommandHandler.
                    vasilhamesMovidos = 0;
                }

                break;
            case TipoMovimentacaoEstoque.Ajuste:
                // Para ajuste, a quantidade do comando representa o novo total em estoque.
                produto.AjustarEstoque(command.Quantidade);
                break;
        }

        // Entrada manual no estoque é, na prática, a compra na distribuidora. Saída manual e ajuste não
        // têm origem comercial: ficam como Manual para não se confundirem com venda.
        var origem = command.Tipo == TipoMovimentacaoEstoque.Entrada
                    ? OrigemMovimentacaoEstoque.Compra
                    : OrigemMovimentacaoEstoque.Manual;

        // Atalho "lançar despesa": a despesa de compra (validada acima, antes de qualquer mutação)
        // nasce no MESMO SaveChanges da movimentação. Ou as duas linhas entram, ou nenhuma — nunca
        // estoque sem despesa nem o inverso.
        if (despesaDaCompra is { } par)
        {
            var (despesa, tipoDaDespesa) = par;
            db.Despesas.Add(despesa);

            // A despesa criada pelo atalho é dado da empresa: audita no MESMO SaveChanges, com
            // EmpresaId explícito (a tabela de auditoria é global, sem interceptor).
            var (usuarioDaDespesa, usuarioIdDaDespesa) =
                await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);

            db.RegistrosAuditoria.Add(new RegistroAuditoria(
                empresaId,
                usuarioIdDaDespesa,
                usuarioDaDespesa,
                RegistroAuditoria.Acoes.DespesaRegistrada,
                $"{DescritorDespesa.Resumo(despesa)} | tipo {tipoDaDespesa.Nome}"
                    + (despesa.DataPagamento is { } pagamento
                        ? $" | paga em {DescritorDespesa.Data(pagamento)}"
                        : $" | vence {DescritorDespesa.Data(despesa.DataVencimento)}"),
                RegistroAuditoria.Origens.App));
        }

        var movimentacao = new MovimentacaoEstoque(command.ProdutoId, command.Tipo, command.Quantidade, command.Motivo, origem: origem);
        db.MovimentacoesEstoque.Add(movimentacao);

        var (usuario, _) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        var tipoHistorico = command.Tipo switch
        {
            TipoMovimentacaoEstoque.Entrada => TipoHistoricoEstoque.Entrada,
            TipoMovimentacaoEstoque.Saida => TipoHistoricoEstoque.Saida,
            _ => TipoHistoricoEstoque.Ajuste,
        };
        var descricao = command.Tipo switch
        {
            TipoMovimentacaoEstoque.Entrada => $"Entrada de {command.Quantidade} produto{(command.Quantidade == 1 ? string.Empty : "s")}",
            TipoMovimentacaoEstoque.Saida => $"Saída de {command.Quantidade} produto{(command.Quantidade == 1 ? string.Empty : "s")}",
            _ => $"Ajuste de estoque para {command.Quantidade}",
        };

        db.HistoricosEstoque.Add(new HistoricoEstoque(
            command.ProdutoId,
            tipoHistorico,
            descricao,
            command.Motivo,
            usuario,
            quantidade: command.Quantidade));

        // Produto que controla vasilhame: um registro adicional descreve o movimento dos vazios na
        // entrada (saída de vazios ao fornecedor, entregues junto com a compra dos cheios).
        if (vasilhamesMovidos > 0)
        {
            var descricaoVasilhame = command.Tipo switch
            {
                TipoMovimentacaoEstoque.Entrada => $"Entrega de {vasilhamesMovidos} vasilhame{(vasilhamesMovidos == 1 ? string.Empty : "s")} ao fornecedor na compra",
                _ => $"Movimentação de {vasilhamesMovidos} vasilhame{(vasilhamesMovidos == 1 ? string.Empty : "s")}",
            };

            db.HistoricosEstoque.Add(new HistoricoEstoque(
                command.ProdutoId,
                TipoHistoricoEstoque.Vasilhame,
                descricaoVasilhame,
                command.Motivo,
                usuario,
                quantidade: vasilhamesMovidos));
        }

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }

    /// <summary>
    /// Cria a despesa de compra de estoque a partir da entrada. Valida que é entrada, que há um tipo
    /// de despesa de vínculo Produto ativo e, quando em aberto, que o vencimento foi informado.
    /// </summary>
    private async Task<(Despesa Despesa, TipoDespesa Tipo)> CriarDespesaDaCompraAsync(
        RegistrarMovimentacaoEstoqueCommand command, Produto produto, decimal valor,
        CancellationToken cancellationToken)
    {
        if (command.Tipo != TipoMovimentacaoEstoque.Entrada)
        {
            throw new InvalidOperationException("Só é possível lançar despesa em entrada de estoque.");
        }

        if (valor <= 0m)
        {
            throw new InvalidOperationException("O valor da despesa deve ser maior que zero.");
        }

        var tipo = await db.TiposDespesa
            .FirstOrDefaultAsync(t => t.Vinculo == VinculoDespesa.Produto && t.Ativo, cancellationToken);

        if (tipo is null)
        {
            throw new InvalidOperationException(
                "Crie um tipo de despesa de compra de estoque (vínculo Produto) antes de lançar a despesa.");
        }

        var hoje = DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));

        if (!command.DespesaPagaNoAto && command.DataVencimentoDespesa is null)
        {
            throw new InvalidOperationException("Informe o vencimento da despesa.");
        }

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);

        var despesa = new Despesa(
            $"Compra de {command.Quantidade} {produto.Nome}",
            tipo.Id,
            valor,
            command.DataVencimentoDespesa ?? hoje,
            command.DespesaPagaNoAto ? hoje : null,
            produtoId: produto.Id,
            quemLancouUsuarioId: usuarioId,
            quemLancouNome: usuario,
            observacao: command.Motivo);

        return (despesa, tipo);
    }
}