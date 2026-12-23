# frozen_string_literal: true

require "json"
require "net/http"
require "timeout"
require "uri"

module Copyblock
  class Gate
    CHECK = "/_copyblock/check"
    COOKIE = "__Host-cb-reading"
    MAX_REPLY = 128 * 1024
    NEVER_CACHE = { "cache-control" => "private, no-store", "cdn-cache-control" => "no-store" }.freeze
    FORWARD = %w[retry-after content-type content-security-policy x-robots-tag].freeze
    BadReply = Class.new(StandardError)

    def initialize(app, settings)
      @app = app
      @key = ENV.fetch("COPYBLOCK_KEY")
      raise ArgumentError, "Set COPYBLOCK_KEY to 64 hexadecimal characters" unless @key.match?(/\A[0-9a-f]{64}\z/i)

      @origin = settings.fetch(:origin)
      uri = URI.parse(@origin)
      unless uri.is_a?(URI::HTTPS) && uri.host && !uri.userinfo && uri.path.empty? &&
             !uri.query && !uri.fragment && (1..65_535).cover?(uri.port)
        raise ArgumentError, "Choose the exact HTTPS origin without a trailing slash"
      end
      @authority = @origin.delete_prefix("https://")
      @pages = settings.fetch(:pages).map { |path| route(path) }
      @assets = settings.fetch(:assets, []).map { |path| route(path) }
      if @pages.empty? || @assets.include?("/") || @pages.any? { |path| asset?(path) }
        raise ArgumentError, "Select pages outside any protected asset folders"
      end
    end

    def call(env)
      path = env["PATH_INFO"].to_s.b
      kind = classify(path)
      return @app.call(env) unless kind
      return stop(403) unless env["SCRIPT_NAME"].to_s.empty? && env["rack.url_scheme"] == "https" &&
                              @authority.casecmp?(env["HTTP_HOST"].to_s)
      check = kind == "check"
      method = env["REQUEST_METHOD"]
      unless check ? method == "POST" : %w[GET HEAD].include?(method)
        return stop(405, "allow" => (check ? "POST" : "GET, HEAD"))
      end

      query = env["QUERY_STRING"].to_s.b
      target = query.empty? ? path : "#{path}?#{query}"
      return stop(400) unless local?(target) && !path.include?("?") && (!check || target == CHECK)
      agent = env["HTTP_USER_AGENT"].to_s
      brands = env["HTTP_SEC_CH_UA"].to_s
      site = env["HTTP_SEC_FETCH_SITE"].to_s
      return stop(400) unless agent.bytesize <= 1024 && brands.bytesize <= 1024 && site.bytesize <= 32 &&
                              [agent, brands, site].all?(&:ascii_only?)

      if check
        return stop(403) unless env["HTTP_ORIGIN"] == @origin && ["", "same-origin"].include?(site)
        fields = answer(env)
        return stop(400) unless fields
      end
      result = decide(method: method, kind: kind, target: target, userAgent: agent, brands: brands,
                      site: site, cookie: reading_cookie(env), nonce: fields ? fields["nonce"] : "",
                      mark: fields ? fields["mark"] : "")
      return result if result

      status, headers, body = @app.call(env)
      headers = headers.dup
      headers.delete("surrogate-control")
      headers.update(NEVER_CACHE)
      [status, headers, body]
    end

    private

    def route(path)
      unless path.is_a?(String) && path.match?(%r{\A/[a-z0-9_./-]*\z}i) && local?(path) &&
             !path.start_with?("/_copyblock")
        raise ArgumentError, "Choose a literal local page or folder"
      end
      path == "/" ? path : path.delete_suffix("/")
    end

    def asset?(path)
      @assets.any? { |root| path == root || path.start_with?("#{root}/") }
    end

    def classify(path)
      # // Match aliases before rejecting ambiguous targets. Never redirect to a normalised path.
      decoded = URI::DEFAULT_PARSER.unescape(path).b.tr("\\", "/")
      segments = []
      decoded.split("/").each do |segment|
        next if segment.empty? || segment == "."
        segment == ".." ? segments.pop : segments.push(segment)
      end
      canonical = "/" + segments.join("/")
      return "check" if canonical == CHECK
      return "page" if @pages.include?(canonical)
      return "asset" if asset?(canonical)
    end

    def local?(target)
      return false unless target && target.bytesize <= 2048 && target.match?(%r{\A/[!-~]*\z}) &&
                          !target.match?(/[\\#]/)
      path = target.split("?", 2).first
      return false if path.include?("//") || path.match?(/%(?:2f|5c|25|00|0d|0a)|%(?![0-9a-f]{2})/i)
      URI::DEFAULT_PARSER.unescape(path).split("/").none? { |part| part == "." || part == ".." }
    end

    def reading_cookie(env)
      matches = env["HTTP_COOKIE"].to_s.split(";").map(&:strip).select { |part| part.start_with?("#{COOKIE}=") }
      return "" unless matches.length == 1
      value = matches.first.delete_prefix("#{COOKIE}=")
      value.match?(/\A[0-9a-f]{32}\z/i) ? value : ""
    end

    def answer(env)
      return unless env["CONTENT_TYPE"].to_s.match?(%r{\Aapplication/x-www-form-urlencoded(?:\s*;\s*charset=utf-8)?\z}i)
      return if env["HTTP_CONTENT_ENCODING"] || !env["rack.input"]
      length = env["CONTENT_LENGTH"].to_s
      return unless length.empty? || (length.match?(/\A\d{1,3}\z/) && (1..512).cover?(length.to_i))
      raw = env["rack.input"].read(513)
      return unless raw && raw.bytesize <= 512 && (length.empty? || length.to_i == raw.bytesize)
      pairs = URI.decode_www_form(raw)
      return unless pairs.length == 2
      fields = pairs.to_h
      return unless fields["nonce"]&.match?(/\A[0-9a-f]{32}\z/i) && fields["mark"]&.match?(/\A[012]\z/)
      fields
    rescue ArgumentError, IOError, SystemCallError
      nil
    end

    def stop(status, headers = {})
      [status, NEVER_CACHE.merge("x-robots-tag" => "noindex, nofollow").merge(headers), []]
    end

    def decide(message)
      payload = JSON.generate(message)
      return stop(400) if payload.bytesize >= 32 * 1024
      # // An explicit nil proxy keeps the local key off environment-configured HTTP proxies.
      http = Net::HTTP.new("127.0.0.1", 7319, nil)
      http.open_timeout = 0.5
      http.read_timeout = http.write_timeout = 2
      http.max_retries = 0
      request = Net::HTTP::Post.new("/v1/check", "Accept-Encoding" => "identity")
      request["Authorization"] = "Bearer #{@key}"
      request.content_type = "application/json"
      request.body = payload
      body = +"".b
      response = Timeout.timeout(2.5) do
        http.request(request) do |reply|
          raise BadReply if reply["content-encoding"] || reply["content-length"].to_i > MAX_REPLY
          reply.read_body do |chunk|
            raise BadReply if chunk.bytesize + body.bytesize > MAX_REPLY
            body << chunk
          end
          raise BadReply if reply["content-length"] && reply["content-length"].to_i != body.bytesize
        end
      end
      relay(response, body, message)
    rescue BadReply, Timeout::Error, IOError, SystemCallError, SocketError, Net::ProtocolError,
           Net::HTTPBadResponse, Net::HTTPHeaderSyntaxError, ArgumentError
      stop(503)
    end

    def single(reply, name)
      values = reply.get_fields(name)
      return unless values
      raise BadReply if values.length != 1 || !values.first.match?(/\A[ -~]{1,4096}\z/)
      values.first
    end

    def relay(reply, body, message)
      status = reply.code.to_i
      return nil if status == 204 && message[:kind] != "check"
      return stop(503) unless [200, 303, 400, 403, 409, 429, 503].include?(status)
      headers = NEVER_CACHE.merge("x-content-type-options" => "nosniff")
      FORWARD.each do |name|
        value = single(reply, name)
        headers[name] = value if value
      end
      if status == 303
        location = single(reply, "location")
        return stop(503) unless message[:kind] == "check" && local?(location)
        headers["location"] = location
      end
      if (cookie = single(reply, "set-cookie"))
        name, *attributes = cookie.split(";").map(&:strip)
        return stop(503) unless name.match?(/\A__Host-cb-reading=[a-f0-9]{32}\z/i) &&
                                name.start_with?("#{COOKIE}=") &&
                                attributes.map(&:downcase).sort == %w[httponly max-age=1200 path=/ samesite=lax secure]
        headers["set-cookie"] = cookie
      end
      unless body.empty?
        return stop(503) unless headers["content-type"]&.match?(%r{\Atext/html;\s*charset=utf-8\z}i) &&
                                headers["content-security-policy"]
      end
      [status, headers, message[:method] == "HEAD" ? [] : [body]]
    end
  end
end
