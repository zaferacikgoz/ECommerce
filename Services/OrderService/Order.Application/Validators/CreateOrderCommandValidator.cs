using ECommerce.Order.Application.Commands;
using ECommerce.Order.Application.Interfaces;
using FluentValidation;

namespace ECommerce.Order.Application.Validators;

public class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator(IProductService productService)
    {
        RuleFor(x => x.Items)
            .NotEmpty()
            .WithMessage("Sipariş en az bir ürün içermelidir.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Quantity)
                .GreaterThan(0)
                .WithMessage("Ürün miktarı 0'dan büyük olmalıdır.");
        });

        RuleFor(x => x)
            .CustomAsync(async (cmd, context, cancellationToken) =>
            {
                var productIds = cmd.Items.Select(i => i.ProductId).Distinct().ToList();
                var invalid = await productService.GetInvalidProductIdsAsync(productIds);
                if (invalid.Count > 0)
                {
                    var ids = string.Join(", ", invalid.Select(g => g.ToString()));
                    context.AddFailure($"Geçersiz veya stokta bulunmayan ürün Id'leri: {ids}");
                }
            });

        RuleFor(x => x.Email)
            .NotEmpty()
            .WithMessage("E-posta adresi zorunludur.")
            .EmailAddress()
            .WithMessage("Lütfen geçerli bir e-posta adresi girin.")
            .MaximumLength(256)
            .WithMessage("E-posta adresi en fazla 256 karakter olabilir.");

        When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber), () =>
        {
            RuleFor(x => x.PhoneNumber)
                .MinimumLength(10)
                .WithMessage("Telefon numarası en az 10 karakter olmalıdır.")
                .MaximumLength(20)
                .WithMessage("Telefon numarası en fazla 20 karakter olabilir.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.IdempotencyKey), () =>
        {
            RuleFor(x => x.IdempotencyKey)
                .MaximumLength(128)
                .WithMessage("Idempotency-Key en fazla 128 karakter olabilir.");
        });
    }
}
