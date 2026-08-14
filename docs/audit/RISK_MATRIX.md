# Risk Matrix - nopCommerce Audit Findings

## Impact vs. Likelihood Matrix

```
IMPACT
   ^
   |
H  |  C1  C2  C3  C6    H1  H2  H3      M1  M2  M4
   |        (CRITICAL) (HIGH)          (MEDIUM)
   |
M  |                           H4  M3              L1
   |
L  |                                       M5  L2  L3  L4  L5
   |
   +---+---+---+---+---+---+---+---+---+---+---+---+---+---+
       LOW     MEDIUM    HIGH      CRITICAL    LIKELIHOOD
```

## Issue Breakdown by Business Context

### Checkout Critical Path (HIGHEST RISK)
These directly impact revenue:
- **C1**: Order placement fails (checkout failure)
- **H1**: Warehouse lookup timeout (shipping calc timeout)
- **H2**: Shipping method calculation slow (checkout hangs)
- **H3**: Redis race condition (cache corruption)
- **C6**: HTTP client hangs (payment gateway timeout)

**Business Impact**: Order abandonment, failed transactions, revenue loss

### Admin/Back-Office (HIGH RISK)
- **C5**: PDF export timeout (invoice generation fails)
- **M1**: Cache invalidation failure (data inconsistency)
- **M3**: Service locator not testable (QA burden)

**Business Impact**: Operational delays, data integrity issues

### Image/Media Operations (MEDIUM RISK)
- **C2**: Picture upload fails (inventory images not loading)

**Business Impact**: Catalog appearance, UX degradation

### Architecture/Scalability (MEDIUM RISK)
- **C3**: Systematic async anti-pattern (scalability ceiling)
- **C4**: Redis startup hangs (container orchestration issues)
- **M4**: Mutex deadlock (concurrent order bottleneck)

**Business Impact**: Inability to scale, high availability issues

### Technical Debt (LOW RISK)
- **L1-L5**: Code quality issues (future maintenance burden)

**Business Impact**: Developer velocity reduction over time

---

## Likelihood Scores (0-10)

| Issue | Base Likelihood | Trigger | Frequency |
|-------|---|---------|-----------|
| C1 | 9 | High concurrent orders (7am-9am) | Daily |
| C2 | 8 | Bulk image uploads, campaigns | Weekly |
| C3 | 7 | High concurrent requests | Continuous |
| C4 | 3 | Redis initialization at startup | On deployment |
| C5 | 6 | End-of-month invoicing, reports | Monthly |
| C6 | 5 | Payment gateway timeout | Sporadic |
| H1 | 8 | Warehouse count >5 | Daily in checkout |
| H2 | 9 | Complex product configurations | Daily in checkout |
| H3 | 4 | Redis reconnection needed | On network fault |
| H4 | 6 | Admin permission checks | Several times/day |
| M1 | 3 | Cache failure (Redis down) | Rare |
| M2 | 2 | Edge case entity retrieval | Rare |
| M3 | 1 | No impact on runtime | N/A |
| M4 | 7 | Minimum order placement interval <5m | If configured |
| M5 | 1 | Edge case null handling | Rare |
| L1-L5 | 2 | Code maintenance | N/A |

---

## Impact Scores (0-10)

| Issue | Revenue Impact | User Impact | Data Impact |
|-------|---|---|---|
| C1 | 10 | 10 | 5 | = 8.3 avg |
| C2 | 5 | 8 | 2 | = 5.0 avg |
| C3 | 9 | 9 | 3 | = 7.0 avg |
| C4 | 8 | 7 | 4 | = 6.3 avg |
| C5 | 6 | 7 | 5 | = 6.0 avg |
| C6 | 9 | 10 | 2 | = 7.0 avg |
| H1 | 8 | 9 | 2 | = 6.3 avg |
| H2 | 9 | 9 | 1 | = 6.3 avg |
| H3 | 4 | 5 | 8 | = 5.7 avg |
| H4 | 3 | 5 | 6 | = 4.7 avg |
| M1 | 3 | 2 | 8 | = 4.3 avg |
| M2 | 1 | 2 | 5 | = 2.7 avg |
| M3 | 0 | 0 | 1 | = 0.3 avg |
| M4 | 5 | 7 | 3 | = 5.0 avg |
| M5 | 0 | 1 | 2 | = 1.0 avg |
| L1-L5 | 0 | 0 | 0 | = 0 avg |

---

## Fix Priority vs. Effort

```
PRIORITY (Impact × Likelihood)
   ^
   |
10 | C1(9×9) C2(8×8) H1(8×8) H2(9×9)
   | 72      64      64      81    ← DO FIRST
 9 |
   |
 8 | H3(5×4) H4(6×6)
   | 20      36
 7 |
   |
 6 | C3(7×7) C4(3×6) C5(6×6) C6(7×5) M4(5×7)
   | 49      18      36      35      35
 5 |
   |
 4 | M1(3×4) M3(1×0) L1-L5
   | 12      0       
 3 |
   |
 2 | M2(2×2) M5(1×2)
   | 4       2
 1 |
   +---+---+---+---+---+---+---+---
       EASY    MEDIUM    HARD    ← EFFORT
       (4h)    (8h)     (16h+)
```

---

## Recommended Fix Order

### Batch 1 (URGENT - Do this week)
1. **H2** - ShippingService N+1 queries (9×9=81) - 12h effort
2. **C1** - OrderProcessingService blocking (9×9=81) - 8h effort
3. **H1** - WarehouseService N+1 queries (8×8=64) - 10h effort

**Rationale**: Maximum checkout impact, fixed today saves revenue loss tomorrow

### Batch 2 (HIGH - Next week)
1. **C2** - PictureService async (8×8=64) - 6h effort
2. **C3** - SyncCodeHelper redesign (7×7=49) - 20h effort
3. **H3** - Redis TOCTOU race (5×4=20) - 4h effort

**Rationale**: Complete critical path fixes, medium effort

### Batch 3 (MEDIUM - Two weeks out)
1. **C6** - NopHttpClient error handling (7×5=35) - 2h effort
2. **M4** - Mutex deadlock (5×7=35) - 8h effort
3. **C4** - Redis async connection (3×6=18) - 6h effort

**Rationale**: Robustness improvements, scalability

### Batch 4 (LOW - Month out)
1. **H4** - AclService N+1 queries (6×6=36) - 4h effort
2. **M1** - Cache error handling (3×4=12) - 2h effort
3. **M2** - GenericAttribute error handling (2×2=4) - 1h effort

**Rationale**: Data consistency, error handling

### Batch 5 (TECHNICAL DEBT - Later)
1. **M3** - Service locator removal (1×0=0) - 4h effort
2. **L1-L5** - Dead code cleanup (0 priority) - 10h effort

**Rationale**: Code quality, no business impact

---

## Total Effort Estimate

- **Batch 1** (Urgent): 30 hours, 5 days
- **Batch 2** (High): 30 hours, 5 days
- **Batch 3** (Medium): 16 hours, 3 days
- **Batch 4** (Low): 7 hours, 2 days
- **Batch 5** (Debt): 14 hours, 3 days

**Total**: ~97 hours (~3 weeks, 2.5 developers)

---

## Risk Acceptance Checklist

- [ ] All CRITICAL issues have assigned owner
- [ ] Batch 1 has start date within 3 days
- [ ] Load tests scheduled for checkout flow
- [ ] Monitoring alerts set for thread pool exhaustion
- [ ] Communication plan for users about ETA
- [ ] Rollback plan if fixes cause regression

---

## Monitoring & Prevention

### Immediate Alerts (Setup Now)
- Thread pool shortage (>80% utilization)
- Redis connection failures
- Order placement timeout >5s (p95)
- Warehouse lookup timeout >2s (p95)
- Shipping calculation timeout >3s (p95)

### Prevention (Add to CI/CD)
- Banned pattern check: `.Result` in async methods
- Banned pattern check: `.Wait()` in non-sync methods
- Query N+1 detection: Loop with DB calls
- Empty catch block detection
- Thread pool saturation tests

### Metrics to Track
- Order placement latency (p50, p95, p99)
- Shipping calculation latency
- Image upload success rate
- Redis operation latency
- Cache hit rate

