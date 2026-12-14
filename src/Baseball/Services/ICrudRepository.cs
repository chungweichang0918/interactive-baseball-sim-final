namespace Baseball.Services;

// 能逐筆新增、修改、刪除的儲存層。IRepository<T> 只會整批讀寫；
// 資料庫版另外實作這個介面，一次只動一列。
public interface ICrudRepository<T> : IRepository<T>
{
    void Insert(T item);
    void Update(T item);
    // 回傳是否真的刪到資料。
    bool Delete(Guid id);
}
