# Open questions and gaps

None of these could be confirmed in a read-only walkthrough. Resolve them before or during the rebuild.
A hands-on session on a test report you are allowed to edit (check in, edit, validate) would answer most of them.

## Must answer before building

- [ ] **Formula language.** What is the syntax for calculated fields, conditional fields and validation equations ("assertions")?
      Can a formula reference other forms, other periods, other reports, or the header (year, undertaking)?
- [ ] **Table types.** What is the full list? "Open table (Y axis)" was seen. What is the name of the fixed type? Is there an X-axis open table, or a multi-dimensional table?
- [ ] **Base types.** What is the full list beyond Decimal and Enum? What are the "Predefined type" options beyond "Custom properties"?
- [ ] **Period types and process types.** What are the full lists? What does Process type **SI** mean?
- [ ] **Aspect** in cell mapping: what is it, and how does it differ from a dimension?
- [ ] **Check in.** Does the button take the lock (the wording is ambiguous)? How is the lock released or overridden, and by whom?
- [ ] **Ready for publish.** Is it a manual transition or automatic? Can a published version be edited, unpublished or rolled back?

## Should answer

- [ ] What is the **Locked** flag on a form version, who sets it, and what does it block?
- [ ] Who uses the three **environments** (internal, sandbox, production)?
- [ ] What are **Analytics** and **ICE**, and what do they receive on publish?
- [ ] How is the **deadline** computed exactly (from period end? with holidays from which calendar?)?
- [ ] What does **Present period submission allowed** mean precisely?
- [ ] How are **undertaking groups** maintained? Is undertaking membership versioned?
- [ ] How are the **signature** min/max and Folder1–3 used at submission time?
- [ ] What are the **default value** semantics for a domain ("[0] N/A")?
- [ ] Is there a **changelog or audit** screen? "Changelog analysis" runs during validation, but no history UI was found.
- [ ] Is the **duplicate report code** (MOD_T on 1019 and 1028) allowed by design?
- [ ] What do the cell colours in the designer mean, exactly?
- [ ] What do the Mapper period-tab icon buttons do? (add / refresh / copy / paste are assumed)
- [ ] Which roles exist beyond per-report rights (e.g. who can create warehouses or dictionary items)?

## Not captured (native dropdowns did not render in screenshots)

- Period type list, Process type list, Division list, Report administrator list.
