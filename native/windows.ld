/*
 * GNU ld 2.47 leaves every preprocessor-generated .rdata.compound_string.*
 * input section as a separate PE output section. Expansion has thousands of
 * them, exceeding the Windows loader's section-count limit. Collect only the
 * dot-suffixed rdata orphans here; the default MinGW script continues to own
 * .rdata and its $-suffixed runtime subsections.
 */
SECTIONS
{
    .rdata_expansion BLOCK(__section_alignment__) :
    {
        *(.rdata.*)
    }
}
INSERT AFTER .rdata;
