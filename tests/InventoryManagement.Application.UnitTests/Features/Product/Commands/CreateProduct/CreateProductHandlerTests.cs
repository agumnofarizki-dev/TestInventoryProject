using DomainCategory = InventoryManagement.Domain.Entities.Category;
using DomainSupplier = InventoryManagement.Domain.Entities.Supplier;

namespace InventoryManagement.Application.UnitTests.Features.Product.Commands.CreateProduct;

public sealed class CreateProductHandlerTests
{
    private readonly IApplicationDbContext _context  = Substitute.For<IApplicationDbContext>();
    private readonly IMapper               _mapper   = Substitute.For<IMapper>();
    private readonly ICacheService         _cache    = Substitute.For<ICacheService>();

    private readonly Guid     _userId   = Guid.NewGuid();
    private readonly DateTime _fixedNow = new(2026, 7, 10, 0, 0, 0, DateTimeKind.Utc);

    private readonly CreateProductHandler _sut;

    public CreateProductHandlerTests()
    {
        _mapper.Map<Domain.Entities.Product>(Arg.Any<object>())
            .Returns(ci =>
            {
                var cmd = (CreateProductCommand)ci.Arg<object>();
                return new Domain.Entities.Product(
                    cmd.Name, cmd.Description,
                    Sku.Of(cmd.Sku),
                    cmd.Barcode is not null ? Barcode.Of(cmd.Barcode) : null,
                    Money.Of(cmd.Price),
                    cmd.CostPrice.HasValue ? Money.Of(cmd.CostPrice.Value) : null,
                    cmd.InitialStock, cmd.LowStockThreshold,
                    cmd.CategoryId, cmd.SupplierId,
                    _userId, _fixedNow);
            });

        _sut = new CreateProductHandler(_context, _mapper, _cache);
    }

    [Fact]
    public async Task Handle_ValidCommand_ReturnsSuccessWithNonEmptyProductId()
    {
        var category = new DomainCategory("Electronics", null, _userId, _fixedNow);
        var (_, _, productDbSet) = SetupContext(
            categories: new List<DomainCategory> { category },
            suppliers:  new List<DomainSupplier>(),
            products:   new List<Domain.Entities.Product>());

        var command = BuildCommand(categoryId: category.Id, supplierId: null);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Id.Should().NotBe(Guid.Empty);
        productDbSet.Received(1).Add(Arg.Any<Domain.Entities.Product>());
        await _context.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ValidCommand_WithAllOptionalFields_ReturnsSuccess()
    {
        var category = new DomainCategory("Electronics", null, _userId, _fixedNow);
        SetupContext(
            categories: new List<DomainCategory> { category },
            suppliers:  new List<DomainSupplier>(),
            products:   new List<Domain.Entities.Product>());

        var command = BuildCommand(
            categoryId:  category.Id,
            description: "A high-quality widget",
            barcode:     "012345678901",
            costPrice:   5.00m,
            supplierId:  null);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _context.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DuplicateSku_ReturnsConflictError()
    {
        var category = new DomainCategory("Electronics", null, _userId, _fixedNow);
        var existingProduct = new Domain.Entities.Product(
            "Existing Widget", null,
            Sku.Of("WIDGET-001"), null,
            Money.Of(5m), null, 0, 0,
            category.Id, null,
            _userId, _fixedNow);

        SetupContext(
            categories: new List<DomainCategory> { category },
            suppliers:  new List<DomainSupplier>(),
            products:   new List<Domain.Entities.Product> { existingProduct });

        var command = BuildCommand(sku: "WIDGET-001", categoryId: category.Id);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Product.DuplicateSku");
        await _context.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DuplicateSku_IsCaseInsensitive()
    {
        var category = new DomainCategory("Electronics", null, _userId, _fixedNow);
        var existingProduct = new Domain.Entities.Product(
            "Existing Widget", null,
            Sku.Of("WIDGET-001"), null,
            Money.Of(5m), null, 0, 0,
            category.Id, null,
            _userId, _fixedNow);

        SetupContext(
            categories: new List<DomainCategory> { category },
            suppliers:  new List<DomainSupplier>(),
            products:   new List<Domain.Entities.Product> { existingProduct });

        var command = BuildCommand(sku: "widget-001", categoryId: category.Id);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Product.DuplicateSku");
    }

    [Fact]
    public async Task Handle_CategoryNotFound_ReturnsNotFoundError()
    {
        SetupContext(
            categories: new List<DomainCategory>(),
            suppliers:  new List<DomainSupplier>(),
            products:   new List<Domain.Entities.Product>());

        var command = BuildCommand(categoryId: Guid.NewGuid());

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Category.NotFound");
        await _context.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SupplierNotFound_ReturnsNotFoundError()
    {
        var category = new DomainCategory("Electronics", null, _userId, _fixedNow);
        SetupContext(
            categories: new List<DomainCategory> { category },
            suppliers:  new List<DomainSupplier>(),
            products:   new List<Domain.Entities.Product>());

        var command = BuildCommand(
            categoryId: category.Id,
            supplierId: Guid.NewGuid());

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Supplier.NotFound");
        await _context.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private (DbSet<DomainCategory>, DbSet<DomainSupplier>, DbSet<Domain.Entities.Product>) SetupContext(
        List<DomainCategory> categories,
        List<DomainSupplier> suppliers,
        List<Domain.Entities.Product> products)
    {
        var categoryDbSet = DbSetMockHelper.Create(categories);
        var supplierDbSet = DbSetMockHelper.Create(suppliers);
        var productDbSet  = DbSetMockHelper.Create(products);

        _context.Categories.Returns(categoryDbSet);
        _context.Suppliers.Returns(supplierDbSet);
        _context.Products.Returns(productDbSet);
        _context.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        return (categoryDbSet, supplierDbSet, productDbSet);
    }

    private static CreateProductCommand BuildCommand(
        string    name              = "Test Widget",
        string?   description       = null,
        string    sku               = "TST-001",
        string?   barcode           = null,
        decimal   price             = 19.99m,
        decimal?  costPrice         = null,
        int       initialStock      = 10,
        int       lowStockThreshold = 2,
        Guid?     categoryId        = null,
        Guid?     supplierId        = null)
        => new(
            name, description, sku, barcode,
            price, costPrice,
            initialStock, lowStockThreshold,
            categoryId ?? Guid.NewGuid(),
            supplierId);
}
