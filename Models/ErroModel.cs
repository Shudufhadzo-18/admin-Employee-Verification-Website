namespace ToBeDeleted.Models
{
    public class ErroModel
    {
        public int code { get; set; }
        public string message { get; set; }  
        public List<ErroModel> errors { get; set; }
    }
}
