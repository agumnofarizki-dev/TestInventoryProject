# Supplier Module

## Purpose

Manages the supplier catalogue used by the Inventory Management System.
Suppliers are linked to Products (each Product has an optional `SupplierId`) and
to InventoryTransaction stock-in records.  The module enforces uniqueness of
supplier names and email addresses, prevents deletion of suppliers that are
referenced by active products, and supports soft delete so that historical records
are preserved.

---

## Folder Structure

```
src/
  InventoryManagement.Application/
    Features/
      Supplier/
        Create/
          CreateSupplierCommand.cs          # MediatR command
          CreateSupplierHandler.cs          # Business logic + persistence
          CreateSupplierRequest.cs          # HTTP input model
          CreateSupplierResponse.cs         # API response DTO
          CreateSupplierValidator.cs        # FluentValidation input rules
        GetById/
          GetSupplierByIdQuery.cs
          GetSupplierByIdHandler.cs
          GetSupplierByIdResponse.cs
        GetSuppliers/
          GetSuppliersQuery.cs
          GetSuppliersHandler.cs
          GetSuppliersResponse.cs           # init-property record (ProjectTo<T>)
          GetSuppliersValidator.cs
        Search/
          SearchSuppliersQuery.cs
          SearchSuppliersHandler.cs
          SearchSuppliersRequest.cs
          SearchSuppliersResponse.cs        # init-property record (ProjectTo<T>)
          SearchSuppliersValidator.cs
        Update/
          UpdateSupplierCommand.cs
          UpdateSupplierHandler.cs
          UpdateSupplierRequest.cs
          UpdateSupplierResponse.cs
          UpdateSupplierValidator.cs
        Delete/
          DeleteSupplierCommand.cs
          DeleteSupplierHandler.cs
          DeleteSupplierResponse.cs
        Common/
          Mappings/
            SupplierProfile.cs              # AutoMapper mappings

  InventoryManagement.API/
    Controllers/
      SuppliersController.cs               # 6 HTTP endpoints

tests/
  InventoryManagement.Application.UnitTests/
    Features/
      Supplier/
        Commands/
          CreateSupplier/
            CreateSupplierCommandValidatorTests.cs
          UpdateSupplier/
            UpdateSupplierCommandValidatorTests.cs
        Queries/
          GetSuppliers/
            GetSuppliersValidatorTests.cs
          SearchSuppliers/
            SearchSuppliersValidatorTests.cs

  InventoryManagement.API.IntegrationTests/
    Controllers/
      CreateSupplierEndpointTests.cs
      GetSupplierByIdEndpointTests.cs
      GetSuppliersEndpointTests.cs
      SearchSuppliersEndpointTests.cs
      UpdateSupplierEndpointTests.cs
      DeleteSupplierEndpointTests.cs
```

---

## Domain Entity

`Supplier` inherits from `SoftDeleteEntity` and resides in
`InventoryManagement.Domain.Entities`.

| Property       | Type           | Required | Notes                                   |
|----------------|----------------|----------|-----------------------------------------|
| `Name`         | `string`       | Yes      | Max 255 chars. Unique among active.     |
| `Email`        | `Email`        | Yes      | Value object. Unique among active.      |
| `Phone`        | `PhoneNumber?` | No       | E.164 format (+country + digits).       |
| `Address`      | `Address?`     | No       | Street (required), City, State, etc.    |
| `ContactPerson`| `string?`      | No       | Max 255 chars.                          |
| `Notes`        | `string?`      | No       | Free text.                              |

Value objects validate at construction time and throw `DomainException` on
invalid input. Handlers catch `DomainException` and return `Error.Validation`.

---

## Business Rules

| Rule                        | Enforced in       |
|-----------------------------|-------------------|
| Name required               | Validator         |
| Name max 200 chars          | Validator         |
| Email required              | Validator         |
| Email valid format          | Validator         |
| Phone not empty when present| Validator         |
| ContactPerson max 255 chars | Validator         |
| Name unique among active    | Handler (DB query)|
| Email unique among active   | Handler (DB query)|
| Cannot delete with products | Handler (DB query)|
| Soft delete only            | Handler           |
| No double-delete            | Handler           |

---

## Search Strategy

Search matches the keyword **case-insensitively** against four fields using
`EF.Functions.Like`:

- `Name`
- `Email.Value`
- `ContactPerson` (when non-null)
- `Phone.Value` (when non-null)

The query is built on top of the global soft-delete query filter so only active
suppliers are searched.  Results are paged and sorted by `Name ASC`, then `Id ASC`
for deterministic ordering of ties.

---

## API Endpoints

All endpoints are under `/api/v1/suppliers`.

| Method   | Path                    | Success        | Description                         |
|----------|-------------------------|----------------|-------------------------------------|
| `POST`   | `/`                     | 201 Created    | Create a new supplier               |
| `GET`    | `/`                     | 200 OK         | Paginated list, sorted by name      |
| `GET`    | `/search?keyword=...`   | 200 OK         | Keyword search, paginated           |
| `GET`    | `/{id}`                 | 200 OK / 404   | Fetch single supplier               |
| `PUT`    | `/{id}`                 | 200 OK         | Full replacement update             |
| `DELETE` | `/{id}`                 | 204 No Content | Soft delete                         |

### Error responses (RFC 7807 ProblemDetails)

| Scenario                         | Status | `title` field                    |
|----------------------------------|--------|----------------------------------|
| Name already used                | 409    | `Supplier.DuplicateName`         |
| Email already used               | 409    | `Supplier.DuplicateEmail`        |
| Supplier not found               | 404    | `Supplier.NotFound`              |
| Supplier already deleted         | 409    | `Supplier.AlreadyDeleted`        |
| Supplier has active products     | 409    | `Supplier.HasActiveProducts`     |
| Invalid email domain value obj   | 422    | `Supplier.InvalidEmail`          |
| Invalid phone value object       | 422    | `Supplier.InvalidPhone`          |
| FluentValidation failure         | 422    | (field-specific message)         |

---

## AutoMapper Notes

`SupplierProfile` registers three maps:

| Source            | Destination                  | Used by               |
|-------------------|------------------------------|-----------------------|
| `Supplier`        | `GetSupplierByIdResponse`    | `IMapper.Map<T>()`    |
| `Supplier`        | `GetSuppliersResponse`       | `ProjectTo<T>()`      |
| `Supplier`        | `SearchSuppliersResponse`    | `ProjectTo<T>()`      |

Because `Supplier` has value-object properties (`Email`, `Phone`), explicit
`ForMember` calls flatten them to their `string` `.Value` equivalents.
`GetSuppliersResponse` and `SearchSuppliersResponse` use `init`-property style
records (not positional records) to satisfy `ProjectTo<T>()`'s requirement for a
parameterless constructor.

---

## Index Recommendations

The following indexes already exist on the `suppliers` table (from
`SupplierConfiguration`):

| Index name                          | Columns   | Type           | Note                              |
|-------------------------------------|-----------|----------------|-----------------------------------|
| `uix_suppliers_email_active`        | `email`   | Partial unique | `WHERE is_deleted = false`        |
| `ix_suppliers_name`                 | `name`    | B-Tree         | Name sort and search              |

### Additional index suggestions (not applied automatically)

| Suggested index                         | Columns                     | Rationale                                             |
|-----------------------------------------|-----------------------------|-------------------------------------------------------|
| `ix_suppliers_contact_person`           | `contact_person`            | Search by contact person uses `LIKE '%...%'` — a GIN trigram index would be far faster on large tables. |
| `ix_suppliers_name_trgm` (GIN trigram)  | `name` using `gin_trgm_ops` | Turns `LIKE '%keyword%'` into an index scan; requires the `pg_trgm` extension. |
| `uix_suppliers_name_active`             | `name`                      | Partial unique (`WHERE is_deleted = false`) to enforce DB-level uniqueness, matching the application-level check. |
