# Owner applicability fixtures

The CU01 file contains the selected applicability objects from the GB catalog responses for four exact bundles. CU04 contains the three exact device-profile leaf blobs, numeric identities and catalog digest/size measurements. Root identifiers and local Main identities come from targets.json. No package payload was downloaded to build the fixtures. The tests supply a synthetic SID and a minimal reachability graph. CrossDevice, Phone Link and Xbox staging expectations come from the owner's reports CU03/CU05.

| Original input | SHA-256 of owner ZIP |
|---|---|
| FIX21-CU01-20261208-123703-16ce45.zip | 668c488ad762c0ab69cbcf53f6d0df4a0e41a433512d43359da18cb026693209 |
| FIX21-CU04-20261208-133050-6daac4.zip | aba2c5928987a153500cd6318fc4b87e5cdeaaeb245ce84d51bbd0d854cc349f |

The LTSC registration fixture uses the pre-generation Full receipt and the independent Stub projection from the owner on 981c27d. It includes the first Full attempt with native success and an unchanged registered Main. The caller SID is synthetic. Hashes and source archives are recorded in the [LTSC owner report](../../../validation/stage-10/remediation/owner-981c27d-ltsc-r2.md).
