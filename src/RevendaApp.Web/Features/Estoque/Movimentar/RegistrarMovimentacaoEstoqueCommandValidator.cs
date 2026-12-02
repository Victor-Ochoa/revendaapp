using FluentValidation;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;

namespace RevendaApp.Web.Features.Estoque.Movimentar;

public sealed class RegistrarMovimentacaoEstoqueCommandValidator : AbstractValidator<RegistrarMovimentacaoEstoqueCommand>
{
    public RegistrarMovimentacaoEstoqueCommandValidator(AppDbContext db)
    {
        RuleFor(x => x.ProdutoId)
            .MustAsync(async (produtoId, cancellationToken) => await db.Produtos.AnyAsync(p => p.Id == produtoId, cancellationToken))
            .WithMessage("Produto não encontrado.");

        RuleFor(x => x.Tipo).IsInEnum();

        RuleFor(x => x.Quantidade)
            .GreaterThan(0).WithMessage("A quantidade deve ser maior que zero.");

        RuleFor(x => x.Motivo)
            .MaximumLength(300);

        RuleFor(x => x.ValorDespesa)
            .GreaterThan(0)
            .When(x => x.ValorDespesa.HasValue)
            .WithMessage("O valor da despesa deve ser maior que zero.");

        RuleFor(x => x.Tipo)
            .Equal(TipoMovimentacaoEstoque.Entrada)
            .When(x => x.ValorDespesa.HasValue)
            .WithMessage("Só é possível lançar despesa em entrada de estoque.");

        // Despesa em aberto sem vencimento é recusada no validador (mensagem de campo, antes do
        // handler). O handler repete a checagem porque é ele que garante o produto intocado.
        RuleFor(x => x.DataVencimentoDespesa)
            .NotNull()
            .When(x => x.ValorDespesa.HasValue && !x.DespesaPagaNoAto)
            .WithMessage("Informe o vencimento da despesa ou marque \"já está paga\".");
    }
}