// ── Files ─────────────────────────────────────────────────────────────────────
//
// This folder will contain:
//
//   ImageStorageService.cs
//     Implements Application.Interfaces.IImageStorage.
//     Uploads, retrieves, and deletes product images.
//     The concrete storage back-end (local disk, Azure Blob Storage, AWS S3)
//     is selected by configuration so no code changes are required to switch.
//
//   StorageSettings.cs
//     Strongly-typed options:
//     { "StorageSettings": { "Provider": "Local|AzureBlob|S3",
//                            "BasePath": "...", "ContainerName": "...",
//                            "ConnectionString": "..." } }
//
// Dependencies added per provider:
//   Azure Blob  — Azure.Storage.Blobs
//   AWS S3      — AWSSDK.S3
//   Local disk  — no extra packages (System.IO)

namespace InventoryManagement.Infrastructure.Files;
