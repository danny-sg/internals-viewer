using InternalsViewer.Query.FullTrace.Symbols;

namespace InternalsViewer.Query.FullTrace.Benchmarks.Symbols;

internal static class SymbolSampleList
{
    public const string Module = "sqlmin";

    private const uint FirstRva = 0x1000;

    private const uint FunctionSize = 0x40;

    public static SymbolSample[] Samples { get; } =
    [
        new("CQScanTableScanNew::GetRow", "CQScanTableScanNew::GetRow(void)", "?GetRow@CQScanTableScanNew@@UEAAEXZ"),
        new("CQScanTableScanNew::Open", "CQScanTableScanNew::Open(void)", "?Open@CQScanTableScanNew@@UEAAXXZ"),
        new("CQScanTableScanNew::Close", "CQScanTableScanNew::Close(void)", "?Close@CQScanTableScanNew@@UEAAXXZ"),
        new("CQScanTableScanNew::CQScanTableScanNew",
            "CQScanTableScanNew::CQScanTableScanNew(CQueryScan *,CXteTableScan *)",
            "??0CQScanTableScanNew@@QEAA@PEAVCQueryScan@@PEAVCXteTableScan@@@Z"),
        new("CQScanHash::GetRow", "CQScanHash::GetRow(void)", "?GetRow@CQScanHash@@UEAAEXZ"),
        new("CQScanRangeNew::Open", "CQScanRangeNew::Open(unsigned __int64 *)", "?Open@CQScanRangeNew@@UEAAXPEA_K@Z"),
        new("CQScanBatchHelper::GetRow", "CQScanBatchHelper::GetRow(void)", "?GetRow@CQScanBatchHelper@@UEAAEXZ"),
        new("CBpQScanColumnStoreScan::BpGetBatchData",
            "CBpQScanColumnStoreScan::BpGetBatchData(void)",
            "?BpGetBatchData@CBpQScanColumnStoreScan@@UEAAPEAVCBpBatch@@XZ"),
        new("CBpXteColumnStoreScan::PbpqsGet",
            "CBpXteColumnStoreScan::PbpqsGet(CQueryScan *)",
            "?PbpqsGet@CBpXteColumnStoreScan@@UEAAPEAVCBpQScan@@PEAVCQueryScan@@@Z"),
        new("CXteTableScan::QScanGet",
            "CXteTableScan::QScanGet(CQueryScan *)",
            "?QScanGet@CXteTableScan@@UEAAPEAVCQScan@@PEAVCQueryScan@@@Z"),
        new("CQueryScan::DestroyQuery", "CQueryScan::DestroyQuery(void)", "?DestroyQuery@CQueryScan@@QEAAXXZ"),
        new("CQueryScan::StartupQuery", "CQueryScan::StartupQuery(BaseXact *)", "?StartupQuery@CQueryScan@@QEAAHPEAVBaseXact@@@Z"),
        new("CQueryExecContext::Init", "CQueryExecContext::Init(BaseXact *)", "?Init@CQueryExecContext@@QEAAHPEAVBaseXact@@@Z"),
        new("BPool::Get",
            "BPool::Get(RecoveryUnit &,PageId const &,int &,LatchBase::LATCH_TYPE,LatchSuspendInfo *,bool)",
            "?Get@BPool@@QEAAPEAUBUF@@AEAVRecoveryUnit@@AEBVPageId@@AEAHW4LATCH_TYPE@LatchBase@@PEAVLatchSuspendInfo@@_N@Z"),
        new("FCB::PostRead", "FCB::PostRead(void *,unsigned int)", "?PostRead@FCB@@QEAAXPEAXI@Z"),
        new("FCB::CheckPageId", "FCB::CheckPageId(PageId,PageId)", "?CheckPageId@FCB@@QEAA_NVPageId@@0@Z"),
        new("LatchBase::ReleaseInternal", "LatchBase::ReleaseInternal(int)", "?ReleaseInternal@LatchBase@@QEAAXH@Z"),
        new("MemoryClerkInternal::AllocatePages",
            "MemoryClerkInternal::AllocatePages(unsigned __int64)",
            "?AllocatePages@MemoryClerkInternal@@QEAAPEAX_K@Z"),
        new("MemoryClerkInternal::FreePages",
            "MemoryClerkInternal::FreePages(void *,unsigned __int64)",
            "?FreePages@MemoryClerkInternal@@QEAAXPEAX_K@Z"),
        new("CMemThread<CMemObj>::Alloc", "CMemThread<CMemObj>::Alloc(unsigned __int64)", "?Alloc@?$CMemThread@VCMemObj@@@@UEAAPEAX_K@Z"),
        new("CMemObj::Free", "CMemObj::Free(void *)", "?Free@CMemObj@@UEAAXPEAX@Z"),
        new("operator new", "operator new(unsigned __int64)", "??2@YAPEAX_K@Z"),
        new("operator delete", "operator delete(void *)", "??3@YAXPEAX@Z"),
        new("CPageInfo::GetOwner", "CPageInfo::GetOwner(void)", "?GetOwner@CPageInfo@@QEBAPEAVIMemObj@@XZ"),
        new("Page::Fix", "Page::Fix(int)", "?Fix@Page@@QEAAXH@Z"),
        new("IndexPageManager::ReleaseHPage",
            "IndexPageManager::ReleaseHPage(HPageHandle &)",
            "?ReleaseHPage@IndexPageManager@@QEAAXAEAVHPageHandle@@@Z"),
        new("IAM_BmapScan::GetNext", "IAM_BmapScan::GetNext(PageId &)", "?GetNext@IAM_BmapScan@@QEAAHAEAVPageId@@@Z"),
        new("SMOLockOrder::Add", "SMOLockOrder::Add(PageRef &)", "?Add@SMOLockOrder@@QEAAXAEAVPageRef@@@Z"),
        new("Record::GetBackPtr", "Record::GetBackPtr(void)", "?GetBackPtr@Record@@QEBAPEFBURowId@@XZ"),
        new("BlobNode::ChildPID", "BlobNode::ChildPID(int)", "?ChildPID@BlobNode@@QEBA?AVPageId@@H@Z"),
        new("CompareVariants", "CompareVariants(CXVariant const &,CXVariant const &)", "?CompareVariants@@YAHAEBVCXVariant@@0@Z"),
        new("ComputeConvertFlags",
            "ComputeConvertFlags(CTypeInfo const &,CTypeInfo const &)",
            "?ComputeConvertFlags@@YAKAEBVCTypeInfo@@0@Z"),
        new("ExceptionBackout::GetCurrentException",
            "ExceptionBackout::GetCurrentException(void)",
            "?GetCurrentException@ExceptionBackout@@QEBAPEBVSQLError@@XZ"),
        new("Filter<int>::Apply", "Filter<int>::Apply(int)", "?Apply@?$Filter@H@@SAXH@Z"),
        new("CompareKeys", "CompareKeys(Map<int,long>,char *)", "?CompareKeys@@YAXV?$Map@HJ@@PEAD@Z"),
        new("CStr::Append", "CStr::Append(char const *,unsigned int)", "?Append@CStr@@QEAAXPEBDI@Z"),
        new("CWStr::Append", "CWStr::Append(wchar_t const *,unsigned int)", "?Append@CWStr@@QEAAXPEB_WI@Z"),
        new("LogMgr::FlushToLSN", "LogMgr::FlushToLSN(LSN)", "?FlushToLSN@LogMgr@@QEAAXVLSN@@@Z"),
        new("`CQueryScan::StartupQuery'::`2'::<lambda_1>::operator()",
            "`CQueryScan::StartupQuery'::`2'::<lambda_1>::operator()(void)",
            "??R<lambda_1>@?1??StartupQuery@CQueryScan@@QEAAHPEAVBaseXact@@@Z@QEBA@XZ"),
        new("CQScanTableScanNew::`vftable'", string.Empty, "??_7CQScanTableScanNew@@6B@", false),
        new("CXteTableScan::`vftable'", string.Empty, "??_7CXteTableScan@@6B@", false),
        new("CBpXteColumnStoreScan::`vftable'", string.Empty, "??_7CBpXteColumnStoreScan@@6B@", false),
        new("CQueryScan::s_cScans", string.Empty, "?s_cScans@CQueryScan@@2JA", false)
    ];

    public static string[] ParameterTypes { get; } =
    [
        "RecoveryUnit &",
        "PageId const &",
        "PageId &",
        "PageId",
        "int &",
        "enum LatchBase::LATCH_TYPE",
        "LatchSuspendInfo *",
        "bool",
        "int",
        "unsigned int",
        "unsigned __int64",
        "unsigned __int64 *",
        "CQueryScan *",
        "CXteTableScan *",
        "CBpBatch *",
        "BUF *",
        "BaseXact *",
        "CXVariant const &",
        "CTypeInfo const &",
        "char const *",
        "wchar_t const *",
        "char *",
        "void *",
        "HPageHandle &",
        "PageRef &",
        "RowId const *",
        "LSN",
        "Map<int,long>",
        "CMemThread<CMemObj> *",
        "IMemObj *"
    ];

    public static SymbolSample[] GetFunctions(int count)
    {
        SymbolSample[] functions = [.. Samples.Where(s => s.IsFunction)];

        var repeated = new SymbolSample[count];

        for (var index = 0; index < count; index++)
        {
            repeated[index] = functions[index % functions.Length];
        }

        return repeated;
    }

    public static string[] GetFunctionNames(int count) => [.. GetFunctions(count).Select(f => f.Name)];

    public static string[] GetParameterTypes(int count)
    {
        var types = new string[count];

        for (var index = 0; index < count; index++)
        {
            types[index] = ParameterTypes[index % ParameterTypes.Length];
        }

        return types;
    }

    public static uint GetRva(int index) => FirstRva + (uint)index * FunctionSize;

    public static SymbolTable Build(int count)
    {
        var builder = new SymbolTable.Builder(count);

        for (var index = 0; index < count; index++)
        {
            var sample = Samples[index % Samples.Length];

            builder.Add(GetRva(index), sample.IsFunction, sample.Name, sample.Signature, sample.DecoratedName);
        }

        return builder.Build();
    }
}
