# Stage 06 owner observations

Source: the 30 November 2026 owner run of product commit `2f342db`, LTSC 26300.10075, system ReFS, standard token. [Validation summary and original file hashes](../../../validation/stage-06/owner-26300.10075/summary.json)

| Fixture | Provenance |
|---|---|
| local.json | Native graph from the original workspace dcat.v1.json, 12 nodes and 11 edges. The earlier CLI local observation has the same nodes, roots, edges and metadata, with an earlier timestamp. |
| online.json | All 55 observed revisions, 14 roots and 44 edges from 10-online-graph.stdout.txt. The v1 report exposes the original WUA metadata for every node. Presentation fields were removed and scoped IDs decoded to GUID/revision pairs. |
| packages.json | All 26 registrations with names occurring in these graphs, including every matching architecture and all declared dependencies. The full owner inventory contained 107 registrations. |
| exact.json | Criteria, full scoped row IDs and original titles of all 52 rows in 15-exact-revision.stdout.txt. That command recorded a flat result. Regression tests join those precise revisions to the separately observed online graph when testing navigation. |

The caller SID is replaced by `S-1-5-21-100-200-300-1001` throughout. Titles, revision IDs, categories, edges, times and download-resource metadata come from the owner records. Package versions and architectures come from PackageManager. The separate ambiguous-publisher test introduces deliberately synthetic conflicting data.
