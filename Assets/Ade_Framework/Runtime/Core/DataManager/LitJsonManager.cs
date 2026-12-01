using LitJson;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ade_Framework 
{
    public class LitJsonManager : Single<LitJsonManager>
    {
        public void Init()
        {
            // 注册导出器：序列化 float 时转换为 double 写入
            JsonMapper.RegisterExporter<float>((obj, writer) =>
            {
                double asDouble = (double)obj;
                writer.Write(asDouble);
            });

            // 注册导入器：当 JSON 中的数值（double）需要转换成 float 时调用
            JsonMapper.RegisterImporter<double, float>((input) =>
            {
                return (float)input;
            });

            // LitJson parses integral JSON values as Int32 while they remain in range.
            JsonMapper.RegisterImporter<int, long>((input) =>
            {
                return input;
            });
        }

        public string ToJson<T>(T data)
        {
            return JsonMapper.ToJson(data);
        }

        public T ToData<T>(string data)
        {
            return JsonMapper.ToObject<T>(data);
        }
    }

}

